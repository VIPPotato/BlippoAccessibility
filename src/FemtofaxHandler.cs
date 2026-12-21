using HarmonyLib;
using TMPro;

namespace BlippoAccess
{
    /// <summary>
    /// Announces Femtofax (email app) content: program names, message text, authors, subjects.
    /// Hooks into FemtofaxProgramFrame for message display and FemtofaxProgramButton for navigation.
    /// </summary>
    public static class FemtofaxHandler
    {
        [HarmonyPatch(typeof(FemtofaxProgramFrame), nameof(FemtofaxProgramFrame.SetCurrentMessageIndex))]
        public static class MessageIndexChangedPatch
        {
            /// <summary>
            /// Announces message text and author when a Femtofax message is displayed.
            /// Reads from cachedText since textField is cleared for typewriter animation.
            /// </summary>
            public static void Postfix(FemtofaxProgramFrame __instance)
            {
                HookLedger.MarkFired(typeof(MessageIndexChangedPatch));
                // Read message from cachedText (textField is empty due to typewriter)
                string messageText = null;
                if (__instance.messageText != null)
                    messageText = __instance.messageText.cachedText;

                // Read author from cachedText/cachedTextAppend
                string author = null;
                if (__instance.authorText != null)
                {
                    string cached = __instance.authorText.cachedText;
                    if (!string.IsNullOrWhiteSpace(cached))
                        author = __instance.authorText.cachedTextAppend;
                }

                // Build announcement: author first, then message body
                string header = "";
                if (!string.IsNullOrEmpty(author))
                    header = author;

                if (!string.IsNullOrEmpty(header))
                    ScreenReader.SayHigh(header);

                if (!string.IsNullOrEmpty(messageText))
                {
                    if (string.IsNullOrEmpty(header))
                        ScreenReader.SayHigh(messageText);
                    else
                        ScreenReader.Say(messageText, false, SayPriority.High);

                    ScreenReader.SetReadableText(messageText);
                }

                DebugLogger.Log(LogCategory.Handler, "FemtofaxHandler",
                    $"Message: {author} - {messageText?.Substring(0, System.Math.Min(messageText?.Length ?? 0, 50))}");
            }
        }

        [HarmonyPatch(typeof(FemtofaxProgramFrame), "OnEnable")]
        public static class FrameOnEnablePatch
        {
            /// <summary>
            /// Announces subject and rating when a Femtofax frame is first shown.
            /// These are set in OnEnable, not in SetCurrentMessageIndex.
            /// </summary>
            public static void Postfix(FemtofaxProgramFrame __instance)
            {
                HookLedger.MarkFired(typeof(FrameOnEnablePatch));
                // Read subject
                string subject = null;
                if (__instance.subjectText != null && __instance.subjectText.textField != null)
                    subject = __instance.subjectText.textField.text;

                // Read rating (stars)
                string rating = null;
                if (__instance.ratingText != null)
                {
                    string r = __instance.ratingText.text;
                    if (!string.IsNullOrEmpty(r) && r.Trim().Length > 0)
                        rating = Loc.Get("femtofax_rating", r.Trim());
                }

                string announcement = "";
                if (!string.IsNullOrEmpty(subject))
                    announcement += subject;
                if (!string.IsNullOrEmpty(rating))
                {
                    if (announcement.Length > 0) announcement += ", ";
                    announcement += rating;
                }

                if (!string.IsNullOrEmpty(announcement))
                    ScreenReader.SayHigh(announcement);

                DebugLogger.Log(LogCategory.Handler, "FemtafaxHandler",
                    $"Frame opened: {subject}, {rating}");
            }
        }

        [HarmonyPatch(typeof(FemtofaxProgramButton), "OnSelect")]
        public static class ProgramButtonSelectPatch
        {
            /// <summary>
            /// Announces the Femtofax program/button name when selected via navigation.
            /// </summary>
            public static void Postfix(FemtofaxProgramButton __instance)
            {
                HookLedger.MarkFired(typeof(ProgramButtonSelectPatch));
                if (__instance == null) return;

                string text = null;
                if (__instance.title != null && __instance.title.textField != null)
                    text = __instance.title.textField.text;

                if (!string.IsNullOrEmpty(text))
                {
                    ScreenReader.Say(text);
                    DebugLogger.Log(LogCategory.Handler, "FemtofaxHandler", $"Button: {text}");
                }
            }
        }
    }
}
