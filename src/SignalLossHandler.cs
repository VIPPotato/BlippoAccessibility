using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces SignalLoss modal popups (warning, prompt, force).
    /// Reads the message text after the modal is shown.
    /// </summary>
    public static class SignalLossHandler
    {
        private static ReviewSnapshot _review;

        private sealed class ReviewSnapshot
        {
            private readonly SignalLoss _owner;
            private readonly SignalLoss.ModalType _type;
            internal readonly string Text;

            internal ReviewSnapshot(SignalLoss owner, SignalLoss.ModalType type, string text)
            { _owner = owner; _type = type; Text = text; }

            internal bool IsCurrent() => _review == this && OwnsModal(_owner, _type);
        }

        private static bool OwnsModal(SignalLoss owner, SignalLoss.ModalType type)
        {
            var manager = GameManager.instance;
            return type != SignalLoss.ModalType.NONE && type == SignalLoss.currentTypeUp && manager != null
                && owner != null && manager.signalLoss == owner && owner.screenEnabled && owner.isActiveAndEnabled;
        }

        internal static void Reset() => _review = null;

        internal static void RestoreReview()
        {
            if (_review != null && _review.IsCurrent()) ScreenReader.UseReadableSnapshot(_review.Text, _review.IsCurrent);
            else
            {
                Reset();
                ScreenReader.SetReadableText(null);
            }
        }

        internal static string GetName(SignalLoss.ModalType type) => type switch
        {
            SignalLoss.ModalType.WARNING => Loc.Get("signal_warning"),
            SignalLoss.ModalType.PROMPT => Loc.Get("signal_prompt"),
            SignalLoss.ModalType.FORCE => Loc.Get("signal_force"),
            _ => Loc.Get("screen_signal_loss")
        };

        [HarmonyPatch(typeof(SignalLoss), nameof(SignalLoss.InvokeModalHandler))]
        public static class InvokeModalPatch
        {
            /// <summary>
            /// Announces the signal loss message and available actions.
            /// </summary>
            public static void Postfix(SignalLoss __instance, SignalLoss.ModalType type)
            {
                HookLedger.MarkFired(typeof(InvokeModalPatch));
                if (!OwnsModal(__instance, type)) return;
                var message = __instance.message;
                var messageLabel = message != null ? message.textField : null;
                string messageText = messageLabel != null && messageLabel.isActiveAndEnabled
                    ? UiText.StripMarkup(messageLabel.text).Trim() : string.Empty;

                BroadcastStatusHandler.Reset();
                ReceiverReadouts.Reset();
                string title = GetName(type);
                string announcement = title;
                if (!string.IsNullOrEmpty(messageText))
                    announcement += $". {messageText}";

                // InvokeModalHandler selects before enabling the panel, so OnSelect
                // alone cannot establish which choices this prompt makes available.
                var options = new System.Collections.Generic.List<string>();
                foreach (var button in new[] { __instance.okButton, __instance.calibrateButton, __instance.ignoreButton })
                {
                    string label = TooltipHandler.Label(button);
                    if (label.Length != 0) options.Add(label);
                }
                if (options.Count != 0)
                {
                    char end = announcement[announcement.Length - 1];
                    announcement += (end == '.' || end == '?' || end == '!' ? " " : ". ") + string.Join(", ", options);
                }
                // Reread the message before its available choices, one choice per line.
                string review = string.IsNullOrEmpty(messageText) ? title : messageText;
                if (options.Count != 0) review += "\n" + string.Join("\n", options);
                _review = new ReviewSnapshot(__instance, type, review);
                RestoreReview();
                ScreenReader.SayHigh(announcement);
                DebugLogger.LogState($"SignalLoss: {type} - {messageText}");
            }
        }
    }
}
