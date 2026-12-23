using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces SignalLoss modal popups (warning, prompt, force).
    /// Reads the message text after the modal is shown.
    /// </summary>
    public static class SignalLossHandler
    {
        [HarmonyPatch(typeof(SignalLoss), nameof(SignalLoss.InvokeModalHandler))]
        public static class InvokeModalPatch
        {
            /// <summary>
            /// Announces the signal loss message and available actions.
            /// </summary>
            public static void Postfix(SignalLoss __instance, SignalLoss.ModalType type)
            {
                HookLedger.MarkFired(typeof(InvokeModalPatch));
                string messageText = null;
                if (__instance.message != null && __instance.message.textField != null)
                    messageText = __instance.message.textField.text;

                string typeName = type switch
                {
                    SignalLoss.ModalType.WARNING => Loc.Get("signal_warning"),
                    SignalLoss.ModalType.PROMPT => Loc.Get("signal_prompt"),
                    SignalLoss.ModalType.FORCE => Loc.Get("signal_force"),
                    _ => Loc.Get("screen_signal_loss")
                };

                string announcement = typeName;
                if (!string.IsNullOrEmpty(messageText))
                    announcement += $". {messageText}";

                ScreenReader.SayHigh(announcement);
                DebugLogger.LogState($"SignalLoss: {type} - {messageText}");
            }
        }
    }
}
