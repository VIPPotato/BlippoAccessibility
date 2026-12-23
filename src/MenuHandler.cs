using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces menu navigation: submenu titles and focused menu button text.
    /// Submenu titles are held briefly so they can be consolidated with the first focused
    /// button (or dropped entirely if the button text echoes the title).
    /// Button announcements are always queued (non-interrupting) so that ongoing speech
    /// like a message body completes before the button is announced.
    /// </summary>
    public static class MenuHandler
    {
        private const float PendingWindowSeconds = 0.5f;

        private static string _lastSubmenuTitle = "";
        private static string _lastButtonText = "";

        private static string _pendingSubmenuTitle = null;
        private static float _pendingSubmenuExpiresAt = 0f;

        /// <summary>
        /// Per-frame tick. Flushes any pending submenu title that aged out without a button
        /// selection arriving to consolidate with.
        /// </summary>
        public static void Update()
        {
            if (_pendingSubmenuTitle != null && Time.realtimeSinceStartup >= _pendingSubmenuExpiresAt)
            {
                string title = _pendingSubmenuTitle;
                _pendingSubmenuTitle = null;
                ScreenReader.SayQueued(title);
                DebugLogger.LogState($"Submenu (fallback): {title}");
            }
        }

        /// <summary>
        /// Reads the visible text from a MenuButton.
        /// Checks the localized text on the button's parent MenuElement chain.
        /// </summary>
        private static string GetButtonText(MenuButton button)
        {
            if (button == null) return null;

            var texts = button.GetComponentsInChildren<TMP_Text>(true);
            if (texts == null || texts.Length == 0) return null;

            string result = "";
            foreach (var text in texts)
            {
                if (text == null || text == button.numberText) continue;
                string content = text.text;
                if (string.IsNullOrEmpty(content)) continue;
                if (result.Length > 0) result += ", ";
                result += content.Trim();
            }

            return string.IsNullOrEmpty(result) ? null : result;
        }

        /// <summary>
        /// True when the button text effectively repeats the submenu title (case/whitespace
        /// insensitive), so announcing both would be redundant.
        /// </summary>
        private static bool IsSubmenuHeaderEcho(string title, string buttonText)
        {
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(buttonText)) return false;
            string a = title.Trim().ToLowerInvariant();
            string b = buttonText.Trim().ToLowerInvariant();
            if (a.Length == 0 || b.Length == 0) return false;
            return a == b || a.Contains(b) || b.Contains(a);
        }

        [HarmonyPatch(typeof(Submenu), nameof(Submenu.Reveal))]
        public static class SubmenuRevealPatch
        {
            /// <summary>
            /// Captures the submenu title as pending. The title is spoken either consolidated
            /// with the first focused button (MenuButtonSelectPatch) or alone after a short
            /// fallback window (MenuHandler.Update).
            /// </summary>
            public static void Postfix(Submenu __instance)
            {
                HookLedger.MarkFired(typeof(SubmenuRevealPatch));
                string title = __instance.title;

                if (string.IsNullOrEmpty(title) && __instance.menuTitleLocalizedText != null
                    && __instance.menuTitleLocalizedText.textField != null)
                {
                    title = __instance.menuTitleLocalizedText.textField.text;
                }

                if (string.IsNullOrEmpty(title) || title == _lastSubmenuTitle) return;

                _lastSubmenuTitle = title;
                _pendingSubmenuTitle = title;
                _pendingSubmenuExpiresAt = Time.realtimeSinceStartup + PendingWindowSeconds;
                DebugLogger.LogState($"Submenu (pending): {title}");
            }
        }

        [HarmonyPatch(typeof(MenuButton), nameof(MenuButton.Select))]
        public static class MenuButtonSelectPatch
        {
            /// <summary>
            /// Announces the focused menu button text, consolidating any pending submenu title.
            /// </summary>
            public static void Postfix(MenuButton __instance)
            {
                HookLedger.MarkFired(typeof(MenuButtonSelectPatch));
                string text = GetButtonText(__instance);
                if (string.IsNullOrEmpty(text)) return;

                bool hadPendingTitle = _pendingSubmenuTitle != null;

                if (text == _lastButtonText && !hadPendingTitle) return;
                _lastButtonText = text;

                string number = __instance.numberText != null ? __instance.numberText.text : "";
                string announcement = string.IsNullOrEmpty(number)
                    ? text
                    : $"{number}, {text}";

                if (hadPendingTitle)
                {
                    string title = _pendingSubmenuTitle;
                    _pendingSubmenuTitle = null;

                    if (!IsSubmenuHeaderEcho(title, text))
                    {
                        announcement = $"{title}. {announcement}";
                    }
                    // Echo case: drop the title, speak only the button.
                }

                ScreenReader.SayQueued(announcement);
                DebugLogger.Log(LogCategory.Handler, "MenuHandler", $"Button: {announcement}");
            }
        }
    }
}
