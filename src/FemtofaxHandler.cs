using System.Collections.Generic;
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
        private static ReviewSnapshot _review;

        private sealed class ReviewSnapshot
        {
            internal readonly FemtofaxProgramFrame Frame;
            internal readonly int MessageIndex;
            internal readonly string Text;

            internal ReviewSnapshot(FemtofaxProgramFrame frame, string text)
            {
                Frame = frame;
                MessageIndex = frame.currentMessageIndex;
                Text = text;
            }

            internal bool IsCurrent() => _review == this && Frame != null && CurrentFrame() == Frame
                && Frame.currentMessageIndex == MessageIndex;
        }

        internal static void Reset() => _review = null;

        private static Femtofax CurrentFax()
        {
            if (GameManager.currentSystemScreen != SystemScreen.Type.FEMTOFAX
                || SignalLoss.up || CreditsHandler.IsActive) return null;
            var bookshelf = Bookshelf.instance;
            if (bookshelf == null || bookshelf.systemScreens == null
                || !bookshelf.systemScreens.TryGetValue(SystemScreen.Type.FEMTOFAX, out var screen)) return null;
            var fax = screen as Femtofax;
            return fax != null && fax.isActiveAndEnabled && fax.screenEnabled ? fax : null;
        }

        private static FemtofaxProgramFrame CurrentFrame()
        {
            var fax = CurrentFax();
            var program = fax != null ? fax.GetProgram() : null;
            if (program == null || !program.isActiveAndEnabled || program == fax.welcomeProgram) return null;
            var frame = program.frame;
            return frame != null && frame.isActiveAndEnabled && frame.currentMessageIndex >= 0 ? frame : null;
        }

        internal static string ReadLocation()
        {
            var fax = CurrentFax();
            if (fax == null) return null;
            var program = fax.GetProgram();
            if (program == null || !program.isActiveAndEnabled) return null;

            if (program == fax.welcomeProgram)
            {
                if (fax.welcomeFrame != null && fax.welcomeFrame.isActiveAndEnabled) return Loc.Get("femtofax_program_list");
                if (fax.welcomeScreen != null && fax.welcomeScreen.isActiveAndEnabled) return Loc.Get("femtofax_welcome");
                return null;
            }

            var frame = program.frame;
            if (frame != null && frame.isActiveAndEnabled)
            {
                // The native frame takes its message list from this program and week on entry.
                // Check the view before the index: a hidden frame can retain a previous message.
                int index = frame.currentMessageIndex;
                var viewer = ViewerData_v1.current;
                var data = program.femtofaxProgramObject;
                if (index >= 0 && viewer is not null && data != null && data.messages != null
                    && data.messages.TryGetValue(viewer.currentWeek, out var issue)
                    && issue != null && issue.messages != null && index < issue.messages.Count)
                    return Loc.Get("femtofax_message_position", index + 1, issue.messages.Count);
                return Loc.Get("femtofax_message_open");
            }

            return program.screen != null && program.screen.isActiveAndEnabled ? Loc.Get("femtofax_program_preview") : null;
        }

        internal static void PrepareReview()
        {
            var frame = CurrentFrame();
            if (frame == null) { Reset(); return; }

            // OnEnable fills the subject and rating after the message callback. Read the
            // finished headers here and the cached author/body, not the typewriter output.
            var lines = new List<string>(4);
            var subjectField = frame.subjectText != null ? frame.subjectText.textField : null;
            string subject = Visible(subjectField) ? UiText.Clean(subjectField.text) : string.Empty;
            if (subject.Length != 0) lines.Add(Loc.Get("message_subject", subject));

            string author = Visible(frame.authorTextField) ? UiText.Clean(CachedAuthor(frame)) : string.Empty;
            if (author.Length != 0) lines.Add(author);

            string rating = Visible(frame.ratingText) ? UiText.Clean(frame.ratingText.text) : string.Empty;
            if (rating.Length != 0)
            {
                if (rating.Trim('*').Length != 0) lines.Add(Loc.Get("femtofax_rating", rating));
                else if (rating.Length == 1) lines.Add(Loc.Get("femtofax_one_star"));
                else lines.Add(Loc.Get("femtofax_multiple_stars", rating.Length));
            }

            if (frame.messageText != null && Visible(frame.messageText.textField))
            {
                string body = UiText.StripMarkup(frame.messageText.cachedText).Trim();
                if (body.Length != 0) lines.Add(body);
            }

            string text = string.Join("\n", lines);
            if (_review == null || _review.Frame != frame || _review.MessageIndex != frame.currentMessageIndex || _review.Text != text)
                _review = new ReviewSnapshot(frame, text);
            ScreenReader.UseReadableSnapshot(_review.Text, _review.IsCurrent);
        }

        private static bool Visible(TMP_Text text) => text != null && text.isActiveAndEnabled;

        private static string CachedAuthor(FemtofaxProgramFrame frame) =>
            frame.authorText != null && !string.IsNullOrWhiteSpace(frame.authorText.cachedText)
            ? frame.authorText.cachedTextAppend : null;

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
                if (__instance == null || CurrentFrame() != __instance) return;
                // Read message from cachedText (textField is empty due to typewriter)
                string messageText = null;
                if (__instance.messageText != null)
                    messageText = __instance.messageText.cachedText;

                string author = CachedAuthor(__instance);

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
                if (_review != null && _review.Frame == __instance) Reset();
                if (__instance == null || CurrentFrame() != __instance) return;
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
