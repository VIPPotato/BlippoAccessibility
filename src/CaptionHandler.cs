using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces video captions via screen reader when they appear.
    /// Only announces when the caption text has no trailing whitespace padding,
    /// which indicates the typewriter animation is complete.
    /// </summary>
    public static class CaptionHandler
    {
        private static string _lastCaption = "";

        [HarmonyPatch(typeof(VideoCaptions), "SetText")]
        public static class SetTextPatch
        {
            /// <summary>
            /// Announces caption text only when it's fully typed (no trailing padding).
            /// </summary>
            public static void Postfix(VideoCaptions __instance)
            {
                HookLedger.MarkFired(typeof(SetTextPatch));
                if (__instance.textField == null) return;

                string text = __instance.textField.text;
                if (string.IsNullOrEmpty(text)) return;

                // The typewriter pads incomplete text with trailing spaces.
                // Only announce when text doesn't end with whitespace padding.
                if (text.Length > 0 && text[text.Length - 1] == ' ') return;

                string trimmed = text.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed == _lastCaption) return;

                _lastCaption = trimmed;
                ScreenReader.Say(trimmed);
                DebugLogger.Log(LogCategory.Handler, "CaptionHandler", $"Caption: {trimmed}");
            }
        }
    }
}
