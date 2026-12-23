using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MelonLoader;

namespace BlippoAccess
{
    /// <summary>
    /// Priority levels for announcements. Controls what gets stored in history.
    /// </summary>
    public enum SayPriority
    {
        /// <summary>Important content the user will likely want to revisit:
        /// screen changes, messages, status text, prompts.</summary>
        High,

        /// <summary>Standard navigation: menu items, submenu titles, channel info.</summary>
        Normal,

        /// <summary>Secondary info: details, people, queued follow-ups.
        /// Spoken but not added to navigable history.</summary>
        Low
    }

    /// <summary>
    /// Wrapper for Tolk screenreader library.
    /// Provides announcement history (F3/F4/F5) and line-by-line reading (Ctrl+Up/Down).
    /// </summary>
    public static class ScreenReader
    {
        #region Native Imports

        [DllImport("Tolk.dll")]
        private static extern void Tolk_Load();

        [DllImport("Tolk.dll")]
        private static extern void Tolk_Unload();

        [DllImport("Tolk.dll")]
        private static extern bool Tolk_IsLoaded();

        [DllImport("Tolk.dll")]
        private static extern bool Tolk_HasSpeech();

        [DllImport("Tolk.dll", CharSet = CharSet.Unicode)]
        private static extern bool Tolk_Output(string text, bool interrupt);

        [DllImport("Tolk.dll")]
        private static extern bool Tolk_Silence();

        [DllImport("Tolk.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr Tolk_DetectScreenReader();

        #endregion

        #region Fields

        private static bool _available = false;
        private static bool _initialized = false;

        private const int HistoryCapacity = 30;
        private static readonly List<string> _history = new List<string>();
        private static int _historyIndex = -1;

        private static string[] _currentLines;
        private static Func<bool> _reviewOwnerActive;
        private static int _lineIndex = -1;

        private const int DuplicateWindowMs = 450;
        private static string _lastSpokenText = null;
        private static int _lastSpokenTick = 0;

        #endregion

        #region Public Methods

        /// <summary>
        /// Initializes Tolk. Call once at mod startup.
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;

            try
            {
                Tolk_Load();
                _available = Tolk_IsLoaded() && Tolk_HasSpeech();

                if (_available)
                {
                    IntPtr srNamePtr = Tolk_DetectScreenReader();
                    string srName = srNamePtr != IntPtr.Zero
                        ? Marshal.PtrToStringUni(srNamePtr)
                        : "Unknown";
                    MelonLogger.Msg($"Screenreader detected: {srName}");
                }
                else
                {
                    MelonLogger.Warning("No screenreader detected or Tolk not available");
                }
            }
            catch (DllNotFoundException)
            {
                MelonLogger.Error("Tolk.dll not found! Place BOTH Tolk.dll AND nvdaControllerClient64.dll in the game folder.");
                _available = false;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"Failed to initialize Tolk: {ex.Message}");
                _available = false;
            }

            _initialized = true;
        }

        /// <summary>
        /// Announces text via the screenreader with Normal priority.
        /// </summary>
        public static void Say(string text, bool interrupt = true)
        {
            Say(text, interrupt, SayPriority.Normal);
        }

        /// <summary>
        /// Announces text via the screenreader with specified priority.
        /// High/Normal priority: added to history. Low priority: spoken only.
        /// </summary>
        public static void Say(string text, bool interrupt, SayPriority priority)
        {
            if (string.IsNullOrEmpty(text)) return;

            // Drop identical text within the dedup window so duplicates don't reach Tolk or history.
            int now = Environment.TickCount;
            if (string.Equals(text, _lastSpokenText, StringComparison.Ordinal)
                && unchecked(now - _lastSpokenTick) < DuplicateWindowMs)
            {
                return;
            }
            _lastSpokenText = text;
            _lastSpokenTick = now;

            DebugLogger.LogScreenReader(text);

            if (priority != SayPriority.Low)
            {
                AddToHistory(text);
            }

            if (!_available) return;

            try
            {
                Tolk_Output(text, interrupt);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"ScreenReader.Say failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Announces with High priority (screen changes, messages, prompts).
        /// </summary>
        public static void SayHigh(string text)
        {
            Say(text, true, SayPriority.High);
        }

        /// <summary>
        /// Queued announcement with Normal priority.
        /// </summary>
        public static void SayQueued(string text)
        {
            Say(text, false, SayPriority.Normal);
        }

        /// <summary>
        /// Queued announcement with Low priority (details, people).
        /// Spoken but not added to navigable history.
        /// </summary>
        public static void SayLow(string text)
        {
            Say(text, false, SayPriority.Low);
        }

        /// <summary>
        /// Stops current speech immediately.
        /// </summary>
        public static void Stop()
        {
            if (!_available) return;

            try
            {
                Tolk_Silence();
            }
            catch { }
        }

        /// <summary>
        /// Shuts down Tolk. Call when the game closes.
        /// </summary>
        public static void Shutdown()
        {
            if (!_initialized) return;

            try
            {
                Tolk_Unload();
            }
            catch { }

            _initialized = false;
            _available = false;
        }

        /// <summary>
        /// Returns true if a screenreader is available.
        /// </summary>
        public static bool IsAvailable => _available;

        #endregion

        #region History

        private static void AddToHistory(string text)
        {
            _history.Add(text);
            if (_history.Count > HistoryCapacity)
                _history.RemoveAt(0);

            // Reset position to end (most recent)
            _historyIndex = _history.Count;
        }

        private static bool HasHistory()
        {
            if (_history.Count != 0) return true;
            OutputDirect(Loc.Get("history_empty"));
            return false;
        }

        /// <summary>
        /// Repeats the most recent announcement. (F5)
        /// </summary>
        public static void RepeatLast()
        {
            if (!HasHistory()) return;

            _historyIndex = _history.Count - 1;
            OutputDirect(_history[_historyIndex]);
        }

        /// <summary>
        /// Reads the previous announcement in history. (F3)
        /// </summary>
        public static void HistoryBack()
        {
            if (!HasHistory()) return;

            // First press from live: go to most recent
            if (_historyIndex >= _history.Count)
                _historyIndex = _history.Count - 1;
            else if (_historyIndex > 0)
                _historyIndex--;

            OutputDirect($"{_historyIndex + 1} of {_history.Count}: {_history[_historyIndex]}");
        }

        /// <summary>
        /// Reads the next announcement in history. (F4)
        /// </summary>
        public static void HistoryForward()
        {
            if (!HasHistory()) return;

            if (_historyIndex < _history.Count - 1)
            {
                _historyIndex++;
                OutputDirect($"{_historyIndex + 1} of {_history.Count}: {_history[_historyIndex]}");
            }
            else
            {
                OutputDirect(Loc.Get("history_end"));
            }
        }

        #endregion

        #region Line-by-Line

        // History is global; the current page and its echo filter are not.
        internal static void ResetContext()
        {
            SetReadableText(null);
            _lastSpokenText = null;
        }

        /// <summary>
        /// Sets the current readable text block for line-by-line navigation.
        /// A screen with multiple panels can supply an additional lifetime check.
        /// </summary>
        public static void SetReadableText(string text) => SetReadableText(text, null);

        // An immutable snapshot supplies its own predicate. Reviewing the same
        // snapshot again must continue from the current line.
        internal static void UseReadableSnapshot(string text, Func<bool> snapshotActive)
        {
            if (snapshotActive != _reviewOwnerActive) SetReadableText(text, snapshotActive);
        }

        internal static void SetReadableText(string text, Func<bool> ownerActive)
        {
            _reviewOwnerActive = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                _currentLines = null;
                _lineIndex = -1;
                return;
            }

            _reviewOwnerActive = ownerActive;
            _currentLines = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            _lineIndex = -1;
        }

        /// <summary>
        /// Reads the next line of the current text block. (Ctrl+Down)
        /// First press reads line 1.
        /// </summary>
        public static void NextLine()
        {
            if (!HasReadableText)
            {
                OutputDirect(Loc.Get("line_no_text"));
                return;
            }

            if (_currentLines.Length == 1)
            {
                OutputDirect(_currentLines[0]);
                return;
            }

            if (_lineIndex < _currentLines.Length - 1)
            {
                _lineIndex++;
                OutputNumberedLine();
            }
            else
            {
                OutputDirect(Loc.Get("line_end"));
            }
        }

        /// <summary>
        /// Reads the previous line of the current text block. (Ctrl+Up)
        /// </summary>
        public static void PreviousLine()
        {
            if (!HasReadableText)
            {
                OutputDirect(Loc.Get("line_no_text"));
                return;
            }

            if (_currentLines.Length == 1)
            {
                OutputDirect(_currentLines[0]);
                return;
            }

            // If never navigated yet, start from the last line
            if (_lineIndex < 0)
                _lineIndex = _currentLines.Length;

            if (_lineIndex > 0)
            {
                _lineIndex--;
                OutputNumberedLine();
            }
            else
            {
                OutputDirect(Loc.Get("line_start"));
            }
        }

        private static void OutputNumberedLine()
        {
            string line = _currentLines[_lineIndex].TrimEnd();
            string position = Loc.Get("line_number", _lineIndex + 1, _currentLines.Length);
            if (line.Length == 0)
            {
                OutputDirect(position);
                return;
            }

            // Keep the text and its position together in one utterance.
            string separator = ".!?…。！？".IndexOf(line[line.Length - 1]) >= 0 ? " " : ". ";
            OutputDirect(line + separator + position);
        }

        /// <summary>
        /// Whether the active context still owns one or more lines of text.
        /// </summary>
        public static bool HasReadableText => _currentLines != null && _currentLines.Length > 0
            && (_reviewOwnerActive == null || _reviewOwnerActive());

        #endregion

        #region Internal

        /// <summary>
        /// Outputs text directly without adding to history (for review commands).
        /// </summary>
        private static void OutputDirect(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            DebugLogger.LogScreenReader($"[review] {text}");

            if (!_available) return;

            try
            {
                Tolk_Output(text, true);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"ScreenReader output failed: {ex.Message}");
            }
        }

        #endregion
    }
}
