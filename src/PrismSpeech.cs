using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BlippoAccess
{
    /// <summary>
    /// Native speech transport: Prism v0.18.4 (https://github.com/ethindp/prism/tree/v0.18.4, MPL-2.0).
    /// ScreenReader is the only caller. The worker owns Prism from initialization onward.
    /// </summary>
    internal static class PrismSpeech
    {
        #region Native imports

        // Cdecl, not the WinAPI default: Prism's C API is __cdecl on Windows.
        // Preload the selected local DLL before resolving these bare-name imports.
        private const string Lib = "prism";

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_init(IntPtr cfg);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void prism_shutdown(IntPtr ctx);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_registry_create_best(IntPtr ctx);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern void prism_backend_free(IntPtr backend);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_backend_name(IntPtr backend);

        // text is a UTF-8 byte array with its own trailing zero. A plain string parameter
        // would marshal as ANSI here, and Prism refuses invalid UTF-8 and speaks nothing.
        // A C bool is one byte, so interrupt must be I1 rather than the default Win32 BOOL.
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern int prism_backend_output(
            IntPtr backend, byte[] text, [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern int prism_backend_stop(IntPtr backend);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_error_string(int error);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_version_string();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        private const int PRISM_OK = 0;

        #endregion

        #region Fields

        private static IntPtr _ctx = IntPtr.Zero;
        private static IntPtr _backend = IntPtr.Zero;

        private static Thread _thread;
        private static readonly object _gate = new object();
        // A List used as a FIFO, not a Queue<T>: building against this game's Managed
        // assemblies, the Unity netstandard facade forwards Queue<T> to an mscorlib that is
        // not in this project's reference closure, so Queue<T> does not compile here
        // (CS1069) while List<T> does.
        private static readonly List<Utterance> _queue = new List<Utterance>();
        private static bool _running;
        private static bool _startupComplete;
        private static bool _freeNative;
        private static volatile bool _available;
        private static string _backendName = "none";

        private struct Utterance
        {
            public byte[] Utf8;
            public bool Interrupt;
            public bool IsStop;
        }

        #endregion

        internal static bool IsAvailable => _available;

        internal static string BackendName => _backendName;

        #region Lifecycle

        /// <summary>
        /// Starts the speech worker and waits for its startup result. Only the worker
        /// calls the backend, including during initialization.
        /// </summary>
        internal static bool Start()
        {
            lock (_gate)
            {
                if (_thread != null) return _available;

                _running = true;
                _startupComplete = false;
                _freeNative = false;
                _thread = new Thread(Run) { IsBackground = true, Name = "BlippoAccess.Prism" };
                try { _thread.Start(); }
                catch (Exception ex)
                {
                    _thread = null;
                    _running = false;
                    Log.Error($"Could not start the Prism worker: {ex.Message}");
                    return false;
                }
                while (!_startupComplete) Monitor.Wait(_gate);
                return _available;
            }
        }

        private static void Run()
        {
            bool ready = false;
            try { ready = TryInitializeNative(); }
            finally
            {
                lock (_gate)
                {
                    _available = _running && ready;
                    _startupComplete = true;
                    Monitor.PulseAll(_gate);
                }
            }

            // Even after failed startup, this worker owns any partial native context.
            Pump();
            lock (_gate)
            {
                if (!_freeNative) return;
            }
            try
            {
                if (_backend != IntPtr.Zero) prism_backend_free(_backend);
                if (_ctx != IntPtr.Zero) prism_shutdown(_ctx);
            }
            catch { }
            _backend = IntPtr.Zero;
            _ctx = IntPtr.Zero;
        }

        private static bool TryInitializeNative()
        {
            try
            {
                string dll = ResolveDllPath();
                if (dll == null)
                {
                    Log.Error("prism.dll not found. Place it in the game's UserLibs folder "
                              + "(or beside BlippoAccess.dll in Mods).");
                    return false;
                }

                if (LoadLibraryW(dll) == IntPtr.Zero)
                {
                    Log.Error($"LoadLibraryW failed for {dll} (Win32 error "
                              + $"{Marshal.GetLastWin32Error()}).");
                    return false;
                }

                _ctx = prism_init(IntPtr.Zero);
                if (_ctx == IntPtr.Zero)
                {
                    Log.Error("prism_init returned NULL; speech is unavailable.");
                    return false;
                }

                _backend = prism_registry_create_best(_ctx);
                if (_backend == IntPtr.Zero)
                {
                    Log.Warning("Speech unavailable: Prism did not create a backend. Is a screen reader running?");
                    return false;
                }

                _backendName = ReadUtf8(prism_backend_name(_backend)) ?? "unknown";
                string version = ReadUtf8(prism_version_string()) ?? "unknown";
                Log.Msg($"Prism {version} ready; backend: {_backendName}");
                return true;
            }
            catch (DllNotFoundException)
            {
                Log.Error("Prism could not be bound. Check the Windows x64 prism.dll in UserLibs.");
                return false;
            }
            catch (Exception ex)
            {
                Log.Error($"Prism initialization failed: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Stops the speech thread. Prism's own context is deliberately left to die with the
        /// process unless the mod is actually unloading: tearing down COM and RPC at game
        /// exit can crash. OnApplicationQuit passes freeNative = false for that reason.
        /// </summary>
        internal static void Stop(bool freeNative)
        {
            Thread t;
            lock (_gate)
            {
                t = _thread;
                if (t == null) return;
                _running = false;
                _available = false;
                _freeNative = freeNative;
                _queue.Clear();
                Monitor.PulseAll(_gate);
            }

            // Keep the worker registered if a native call outlasts this bounded wait.
            try
            {
                if (!t.Join(500)) return;
            }
            catch { return; }
            lock (_gate)
            {
                if (_thread == t) _thread = null;
            }
        }

        #endregion

        #region Queue

        /// <summary>
        /// Queues one text for the speech thread. Returns immediately.
        /// </summary>
        internal static void Speak(string text, bool interrupt)
        {
            if (!_available || string.IsNullOrEmpty(text)) return;
            byte[] utf8 = EncodeUtf8(text);
            lock (_gate)
            {
                if (!_available) return;
                _queue.Add(new Utterance
                {
                    Utf8 = utf8,
                    Interrupt = interrupt,
                    IsStop = false
                });
                Monitor.Pulse(_gate);
            }
        }

        // No speech text is logged here, even when Prism reports an error.
        internal static void SpeakTransient(string text) => Speak(text, false);

        /// <summary>
        /// Converts one text to the exact bytes handed to Prism: UTF-8 with a trailing zero,
        /// no byte-order mark.
        ///
        /// The accents are kept on purpose. Prism refuses invalid UTF-8 and then says nothing
        /// at all, so stripping accents to make a silence disappear would hide the bug rather
        /// than fix it.
        /// </summary>
        internal static byte[] EncodeUtf8(string text)
        {
            return new UTF8Encoding(false).GetBytes(text + "\0");
        }

        /// <summary>
        /// Queues a stop and discards anything still waiting.
        /// </summary>
        internal static void Silence()
        {
            lock (_gate)
            {
                if (!_available) return;
                _queue.Clear();
                _queue.Add(new Utterance { IsStop = true });
                Monitor.Pulse(_gate);
            }
        }

        private static void Pump()
        {
            while (true)
            {
                Utterance item;
                lock (_gate)
                {
                    while (_running && _queue.Count == 0)
                    {
                        Monitor.Wait(_gate);
                    }
                    if (!_running) return;
                    item = _queue[0];
                    _queue.RemoveAt(0);
                }

                try
                {
                    if (item.IsStop)
                    {
                        prism_backend_stop(_backend);
                        continue;
                    }

                    int rc = prism_backend_output(_backend, item.Utf8, item.Interrupt);

                    // Output can include both speech and braille. Do not retry on an error:
                    // it may already have reached one channel. Never log the payload here.
                    if (rc != PRISM_OK)
                    {
                        string error = ReadUtf8(prism_error_string(rc)) ?? "unknown error";
                        Log.Warning($"prism_backend_output: {error} (code {rc})");
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"Prism speech command failed ({ex.GetType().Name}).");
                }
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Finds prism.dll, preferring UserLibs. Also checks beside the mod assembly and
        /// in the game root for manual installs.
        /// </summary>
        private static string ResolveDllPath()
        {
            foreach (string dir in CandidateDirectories())
            {
                if (string.IsNullOrEmpty(dir)) continue;

                try
                {
                    string candidate = Path.Combine(dir, "prism.dll");
                    if (File.Exists(candidate)) return Path.GetFullPath(candidate);
                }
                catch { }
            }

            return null;
        }

        private static IEnumerable<string> CandidateDirectories()
        {
            string gameRoot = null;
            try { gameRoot = Path.GetFullPath("."); } catch { }

            string modDir = null;
            try
            {
                string asm = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(asm)) modDir = Path.GetDirectoryName(asm);
            }
            catch { }

            if (gameRoot != null)
            {
                yield return Path.Combine(gameRoot, "UserLibs");
                yield return Path.Combine(gameRoot, "Mods");
                yield return gameRoot;
            }

            if (modDir != null)
            {
                yield return modDir;
                string parent = null;
                try { parent = Path.GetDirectoryName(modDir); } catch { }
                if (parent != null)
                {
                    yield return Path.Combine(parent, "UserLibs");
                    yield return parent;
                }
            }
        }

        /// <summary>
        /// Decodes a NUL-terminated UTF-8 string Prism returned.
        /// Marshal.PtrToStringUTF8 does not exist on .NET Framework 4.x, so the pointer is
        /// walked to its terminator by hand.
        /// </summary>
        private static string ReadUtf8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return null;

            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0) len++;
            if (len == 0) return string.Empty;

            byte[] bytes = new byte[len];
            Marshal.Copy(ptr, bytes, 0, len);
            return Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// MelonLogger calls isolated behind NoInlining.
        ///
        /// A try/catch does NOT protect a call into an assembly that may be missing:
        /// assembly resolution happens when the JIT compiles the method, before any handler
        /// inside it is active. Keeping each MelonLogger call in its own non-inlined method
        /// means this file can also be compiled into a desktop harness, where MelonLoader
        /// is absent, without the speech thread dying on a FileNotFoundException.
        /// </summary>
        private static class Log
        {
            internal static void Msg(string text)
            {
                try { MsgCore(text); } catch { Console.WriteLine($"[prism] {text}"); }
            }

            internal static void Warning(string text)
            {
                try { WarningCore(text); } catch { Console.WriteLine($"[prism][warn] {text}"); }
            }

            internal static void Error(string text)
            {
                try { ErrorCore(text); } catch { Console.WriteLine($"[prism][error] {text}"); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void MsgCore(string text) { MelonLoader.MelonLogger.Msg(text); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void WarningCore(string text) { MelonLoader.MelonLogger.Warning(text); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ErrorCore(string text) { MelonLoader.MelonLogger.Error(text); }
        }

        #endregion
    }
}
