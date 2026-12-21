using HarmonyLib;
using TMPro;

namespace BlippoAccess
{
    /// <summary>
    /// Announces message content when a message is opened in the Messages screen.
    /// Reads subject and body text immediately instead of waiting for typewriter animation.
    /// </summary>
    public static class MessageHandler
    {
        [HarmonyPatch(typeof(MessageDisplay), "SubmenuRevealHandler", MethodType.Normal)]
        public static class MessageRevealPatch
        {
            /// <summary>
            /// When a message is opened, announce subject and full body text.
            /// Runs before the typewriter animation starts.
            /// </summary>
            public static void Prefix(MessageDisplay __instance)
            {
                HookLedger.MarkFired(typeof(MessageRevealPatch));
                string subject = GetNoteText(__instance.subjectNote);
                string body = GetNoteText(__instance.bodyNote);

                if (!string.IsNullOrEmpty(subject))
                {
                    ScreenReader.SayHigh(Loc.Get("message_subject", subject));
                    DebugLogger.Log(LogCategory.Handler, "MessageHandler", $"Subject: {subject}");
                }

                if (!string.IsNullOrEmpty(body))
                {
                    ScreenReader.Say(body, false, SayPriority.High);
                    // Set as readable text for Ctrl+Up/Down line-by-line navigation
                    ScreenReader.SetReadableText(body);
                    DebugLogger.Log(LogCategory.Handler, "MessageHandler", $"Body: {body}");
                }
            }
        }

        /// <summary>
        /// Extracts text from a MenuNote via its LocalizedText.textField (TMP_Text).
        /// </summary>
        private static string GetNoteText(MenuNote note)
        {
            if (note == null || note.localizedText == null) return null;

            var textField = note.localizedText.textField;
            if (textField == null) return null;

            string text = textField.text;
            return string.IsNullOrEmpty(text) ? null : text.Trim();
        }
    }
}
