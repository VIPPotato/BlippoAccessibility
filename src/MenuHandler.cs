using HarmonyLib;
using TMPro;

namespace BlippoAccess
{
    /// <summary>
    /// Announces menu navigation: submenu titles and focused menu button text.
    /// </summary>
    public static class MenuHandler
    {
        private static string _lastSubmenuTitle = "";
        private static string _lastButtonText = "";

        /// <summary>
        /// Reads the visible text from a MenuButton.
        /// Checks the localized text on the button's parent MenuElement chain.
        /// </summary>
        private static string GetButtonText(MenuButton button)
        {
            if (button == null) return null;

            // MenuButton sits alongside or contains a MenuElement with localizedText
            // Try getting text from the button's TMP_Text components
            var texts = button.GetComponentsInChildren<TMP_Text>(true);
            if (texts == null || texts.Length == 0) return null;

            // Build readable text from non-number, non-empty text fields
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

        [HarmonyPatch(typeof(Submenu), nameof(Submenu.Reveal))]
        public static class SubmenuRevealPatch
        {
            /// <summary>
            /// Announces the submenu title when a new submenu is shown.
            /// </summary>
            public static void Postfix(Submenu __instance)
            {
                string title = __instance.title;

                // Try localized text if title field is empty
                if (string.IsNullOrEmpty(title) && __instance.menuTitleLocalizedText != null
                    && __instance.menuTitleLocalizedText.textField != null)
                {
                    title = __instance.menuTitleLocalizedText.textField.text;
                }

                if (string.IsNullOrEmpty(title) || title == _lastSubmenuTitle) return;

                _lastSubmenuTitle = title;
                ScreenReader.Say(title);
                DebugLogger.LogState($"Submenu: {title}");
            }
        }

        [HarmonyPatch(typeof(MenuButton), nameof(MenuButton.Select))]
        public static class MenuButtonSelectPatch
        {
            /// <summary>
            /// Announces the focused menu button text.
            /// </summary>
            public static void Postfix(MenuButton __instance)
            {
                string text = GetButtonText(__instance);
                if (string.IsNullOrEmpty(text)) return;
                if (text == _lastButtonText) return;

                _lastButtonText = text;

                // Include button number for orientation
                string number = __instance.numberText != null ? __instance.numberText.text : "";
                string announcement = string.IsNullOrEmpty(number)
                    ? text
                    : $"{number}, {text}";

                ScreenReader.Say(announcement);
                DebugLogger.Log(LogCategory.Handler, "MenuHandler", $"Button: {announcement}");
            }
        }
    }
}
