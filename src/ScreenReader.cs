using System;
using System.Collections.Generic;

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
    /// The mod's speech service. Only <see cref="PrismSpeech"/> calls the native library.
    /// Provides announcement history (F3/F4/F5) and line-by-line reading (Ctrl+Up/Down).
    /// </summary>
    public static class ScreenReader
    {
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
        /// Starts the speech transport. Call once at mod startup.
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _available = PrismSpeech.Start();
            _initialized = true;
        }

        /// <summary>
        /// Announces text via the screenreader with Normal priority.
        /// </summary>
        public static void Say(string text, bool interrupt = false)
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

            // Drop identical text within the dedup window before speech or history.
            int now = Environment.TickCount;
            if (string.Equals(text, _lastSpokenText, StringComparison.Ordinal)
                && unchecked(now - _lastSpokenTick) < DuplicateWindowMs)
            {
                return;
            }
            _lastSpokenText = text;
            _lastSpokenTick = now;

            Submit(text, interrupt, priority);
        }

        // Deliberate F6 repeats are requests, not duplicate UI callbacks.
        internal static void SayRequested(string text) => SayDistinct(text);

        // The caption producer has already deduplicated by native cue identity.
        internal static void SayDistinct(string text)
        {
            if (!string.IsNullOrEmpty(text)) Submit(text, false, SayPriority.Normal);
        }

        private static void Submit(string text, bool interrupt, SayPriority priority)
        {
            DebugLogger.LogScreenReader(text);

            if (priority != SayPriority.Low)
            {
                AddToHistory(text);
            }

            if (!_available) return;
            PrismSpeech.Speak(text, interrupt);
        }

        // Queues a private readout without deduplication, history, or speech-text logs.
        internal static void SayTransientRequested(string text)
        {
            if (_available && !string.IsNullOrEmpty(text)) PrismSpeech.SpeakTransient(text);
        }

        /// <summary>
        /// Announces with High priority (screen changes, messages, prompts).
        /// </summary>
        public static void SayHigh(string text)
        {
            Say(text, false, SayPriority.High);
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
        /// Requests a stop and discards queued speech.
        /// </summary>
        public static void Stop()
        {
            if (!_available) return;
            PrismSpeech.Silence();
        }

        /// <summary>
        /// Shuts down the speech worker when the game closes.
        /// </summary>
        public static void Shutdown()
        {
            if (!_initialized) return;
            // Leave Prism's COM and RPC teardown to process exit.
            PrismSpeech.Stop(freeNative: false);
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
            PrismSpeech.Speak(text, false);
        }

        #endregion
    }
}
