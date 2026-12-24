using HarmonyLib;
using TMPro;
using UnityEngine.UI;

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
                var inbox = MenuHandler.CurrentInboxScreen();
                var menu = __instance != null ? __instance.submenu : null;
                if (!OwnsReview(inbox, __instance, menu)) return;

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
                    DebugLogger.Log(LogCategory.Handler, "MessageHandler", $"Body: {body}");
                }

                // The native handler clears the full body to run the typewriter.
                // Keep the text captured above, not the changing rendered field.
                string heading = UiText.Clean(subject);
                if (heading.Length != 0) heading = Loc.Get("message_subject", heading);
                string paragraphs = UiText.StripMarkup(body).Trim();
                string review = heading.Length == 0 ? paragraphs : paragraphs.Length == 0 ? heading : heading + "\n" + paragraphs;
                ScreenReader.SetReadableText(review, () => OwnsReview(inbox, __instance, menu));
            }
        }

        private static bool OwnsReview(Messages inbox, MessageDisplay display, Submenu menu) =>
            inbox != null && display != null && display.isActiveAndEnabled && menu != null
            && display.submenu == menu && inbox.messageDisplay == display && inbox.messageSubmenu == menu
            && inbox.currentSubmenu == menu && MenuHandler.CurrentInboxScreen() == inbox;

        private static SubmenuMessageList CurrentInboxPage(Messages inbox)
        {
            if (inbox == null || inbox.currentSubmenu == null) return null;
            foreach (var page in new[] { inbox.page1, inbox.page2, inbox.page3, inbox.page4, inbox.page5 })
                if (page != null && page.isActiveAndEnabled && page.submenu == inbox.currentSubmenu) return page;
            return null;
        }

        internal static bool IsInboxListOpen() => CurrentInboxPage(MenuHandler.CurrentInboxScreen()) != null;

        internal static string ReadInboxSummary()
        {
            var inbox = MenuHandler.CurrentInboxScreen();
            var page = CurrentInboxPage(inbox);
            if (page == null || inbox.receivedMessages == null) return null;

            // The property getter creates missing save state. Read the loaded field instead.
            var status = ViewerData_v1.current?._messagesInInbox;
            if (status == null) return null;

            int total = 0, unread = 0;
            foreach (var row in inbox.receivedMessages)
            {
                if (row == null || row.message == null || string.IsNullOrEmpty(row.message.id)) continue;
                total++;
                // Other pages' flag sprites may not have been refreshed since reading a message.
                if (status.ContainsKey(row.message.id) && status[row.message.id] is ViewerData.MessageStatus entry && !entry.read)
                    unread++;
            }

            string position = DescribeInboxPage(page);
            return position == null ? Loc.Get("message_inbox_summary", total, unread)
                : Loc.Get("message_inbox_summary_page", total, unread, position);
        }

        internal static string ReadInboxPagePosition(Messages inbox) => DescribeInboxPage(CurrentInboxPage(inbox));

        private static string DescribeInboxPage(SubmenuMessageList page)
        {
            if (page == null || page.messagesPips == null || page.messagesPips.pips == null) return null;
            var dots = page.messagesPips.pips;

            // The game configures the individual dots before displaying their parent.
            int count = 0;
            foreach (var pip in dots)
                if (IsConfiguredDot(pip)) count++;

            int number = page.pageNumber;
            return count > 1 && number >= 1 && number <= count && IsConfiguredDot(dots[number - 1])
                ? Loc.Get("message_page_position", number, count) : null;
        }

        private static bool IsConfiguredDot(Image pip) => pip != null && pip.enabled && pip.gameObject.activeSelf;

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
