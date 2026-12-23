using System.Collections.Generic;

namespace BlippoAccess
{
    /// <summary>
    /// Centralized localization for the accessibility mod.
    /// All screenreader strings go through Loc.Get().
    /// </summary>
    public static class Loc
    {
        #region Fields

        private static bool _initialized = false;
        private static string _currentLang = "en";

        private static readonly Dictionary<string, string> _english = new();

        #endregion

        #region Public Methods

        /// <summary>
        /// Initializes localization. Call once at mod startup.
        /// </summary>
        public static void Initialize()
        {
            InitializeStrings();
            RefreshLanguage();
            _initialized = true;
        }

        /// <summary>
        /// Refreshes language based on game setting.
        /// Call when player changes language.
        /// </summary>
        public static void RefreshLanguage()
        {
            // TODO: Detect game language once analyzed in Phase 1
            _currentLang = "en";
        }

        /// <summary>
        /// Gets a localized string.
        /// </summary>
        public static string Get(string key)
        {
            if (!_initialized) Initialize();

            if (_english.TryGetValue(key, out string value))
                return value;

            // Fallback: key itself (helps debugging)
            return key;
        }

        /// <summary>
        /// Gets a localized string with placeholders {0}, {1}, etc.
        /// </summary>
        public static string Get(string key, params object[] args)
        {
            string template = Get(key);
            try
            {
                return string.Format(template, args);
            }
            catch
            {
                return template;
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// All mod strings defined here.
        /// </summary>
        private static void InitializeStrings()
        {
            // ===== GENERAL =====
            _english["mod_loaded"] = "BlippoAccess loaded. F1 for help.";
            _english["help_keys"] = "F1 Help. F2 Current screen. F5 Repeat. F3 and F4 History back and forward. F6 Elapsed time on broadcast, or read credits section. Control Up and Down for line by line. F11 Hook diagnostics. F12 Debug mode.";
            _english["current_screen"] = "Current screen: {0}";

            // ===== HOOK DIAGNOSTICS =====
            _english["diag_summary"] = "Hook status. Called: {0}. No recorded call: {1}. Failed checks: {2}.";
            _english["diag_broken"] = "Failures: {0}.";
            _english["diag_startup_warning"] = "Warning. Accessibility checks failed: {0}. Press F11 for details.";

            // ===== HISTORY & LINE NAVIGATION =====
            _english["history_end"] = "End of history";
            _english["line_no_text"] = "No text to read";
            _english["line_number"] = "Line {0} of {1}";
            _english["line_end"] = "End of text";
            _english["line_start"] = "Start of text";

            // ===== SCREENS =====
            _english["screen_control_menu"] = "Control Menu";
            _english["screen_messages"] = "Messages";
            _english["screen_tuner"] = "Tuner Calibration";
            _english["screen_packette"] = "Packette Load";
            _english["screen_credits"] = "Credits";
            _english["screen_guide"] = "Program Guide";
            _english["screen_broadcast"] = "Broadcast";
            _english["screen_femtofax"] = "Femtofax";
            _english["screen_signal_loss"] = "Signal Lost";

            // ===== GUIDE =====
            _english["guide_channel"] = "Channel {0}";
            _english["guide_rated"] = "Rated {0}";

            // ===== PACKETTE =====
            _english["packette_scan_complete"] = "Scan complete";
            _english["packette_nav_hint"] = "Press Backspace to start navigating the program guide";

            // ===== SIGNAL LOSS =====
            _english["signal_warning"] = "Signal Warning";
            _english["signal_prompt"] = "Signal Loss";
            _english["signal_force"] = "Signal Lost";

            // ===== FEMTOFAX =====
            _english["femtofax_rating"] = "Rating: {0}";

            // ===== BROADCAST =====
            _english["broadcast_elapsed"] = "{0} of {1} seconds, {2} percent";
            _english["broadcast_channel"] = "Channel {0}, {1}";
            _english["broadcast_channel_number"] = "Channel {0}";

            // ===== NEW MESSAGE ALERT =====
            _english["new_message_alert"] = "New message received";

            // ===== TUNER CALIBRATION =====
            _english["tuner_locked"] = "locked";
            _english["tuner_unlocked"] = "unlocked";
            _english["tuner_all_tuned"] = "All frequencies locked";

            // ===== CREDITS =====
            _english["credits_section"] = "Credits";

            // ===== MESSAGES =====
            _english["message_subject"] = "Subject: {0}";
        }

        #endregion
    }
}
