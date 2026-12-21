using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces screen transitions so the user always knows where they are.
    /// Patches GameManager.ChangeSystemScreen().
    /// </summary>
    public static class ScreenHandler
    {
        private static SystemScreen.Type _lastAnnounced = (SystemScreen.Type)(-1);

        internal static void Reset()
        {
            _lastAnnounced = (SystemScreen.Type)(-1);
            CreditsHandler.Reset();
            GuideHandler.ResetBroadcastReview();
            MenuHandler.Reset();
            SignalLossHandler.Reset();
            ClearScreenState();
        }

        private static void ClearScreenState()
        {
            ScreenReader.ResetContext();
            MenuHandler.ResetInbox();
            FemtofaxHandler.Reset();
            PacketteHandler.Reset();
            TunerCalibrationHandler.Reset();
            ReceiverReadouts.Reset();
            CaptionHandler.Reset();
            BroadcastStatusHandler.Reset();
            GuideHandler.Reset();
        }

        /// <summary>
        /// Returns a readable name for the screen type.
        /// </summary>
        public static string GetScreenName(SystemScreen.Type type)
        {
            return type switch
            {
                SystemScreen.Type.CONTROL_MENU => Loc.Get("screen_control_menu"),
                SystemScreen.Type.MESSAGES => Loc.Get("screen_messages"),
                SystemScreen.Type.TUNER_CALIBRATION => Loc.Get("screen_tuner"),
                SystemScreen.Type.PACKETTE_LOAD => Loc.Get("screen_packette"),
                SystemScreen.Type.CREDITS => Loc.Get("screen_credits"),
                SystemScreen.Type.PROGRAM_GUIDE => Loc.Get("screen_guide"),
                SystemScreen.Type.BROADCAST_DISPLAY => Loc.Get("screen_broadcast"),
                SystemScreen.Type.FEMTOFAX => Loc.Get("screen_femtofax"),
                SystemScreen.Type.SIGNAL_LOSS => Loc.Get("screen_signal_loss"),
                _ => type.ToString()
            };
        }

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.ChangeSystemScreen))]
        public static class ChangeSystemScreenPatch
        {
            /// <summary>
            /// Announces the screen name after the game switches to it.
            /// </summary>
            public static void Postfix(SystemScreen.Type __0)
            {
                HookLedger.MarkFired(typeof(ChangeSystemScreenPatch));
                // The old roll can remain active until the midpoint, even on a retune
                // that requests BROADCAST_DISPLAY again.
                CreditsHandler.OnScreenRequested(__0);
                if (__0 == _lastAnnounced) return;

                _lastAnnounced = __0;
                if (__0 != SystemScreen.Type.CONTROL_MENU) MenuHandler.Reset();
                ClearScreenState();

                // FORCE opens the prompt before requesting the full-screen effect.
                if (__0 == SystemScreen.Type.SIGNAL_LOSS && SignalLoss.up)
                {
                    SignalLossHandler.RestoreReview();
                    return;
                }

                string name = GetScreenName(__0);
                ScreenReader.SayHigh(name);
                DebugLogger.LogState($"Screen changed to: {__0}");
            }
        }
    }
}
