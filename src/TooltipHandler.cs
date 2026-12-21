using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces focused GuideButton labels and native tooltips.
    /// Hooks into GameManager.EnableTooltip and GuideButton.OnSelect.
    /// </summary>
    public static class TooltipHandler
    {
        private static string _lastTooltip = "";

        internal static string Label(GuideButton button)
        {
            if (button == null || !button.isActiveAndEnabled) return "";
            var label = button.GetComponent<NobleRobot.LocalizedTextControllerAppend>();
            string text = label != null && label.textField != null
                ? UiText.Clean(label.textField.text) : "";
            if (text.Length == 0 && ProgramGuide.instance != null && button.button != null
                && button.button == ProgramGuide.instance.returnToBroadcastButton)
                return Loc.Get("guide_return");
            if (text.Length == 0 && button.localizedStringObject != null)
            {
                try { text = UiText.Clean(button.localizedStringObject.displayString); }
                catch (System.Exception ex) { DebugLogger.LogState("Guide button label: " + ex.Message); }
            }
            return text.Length == 0 ? UiText.Clean(button.name) : text;
        }

        [HarmonyPatch(typeof(GuideButton), "OnSelect")]
        public static class GuideButtonSelectPatch
        {
            /// <summary>
            /// Reads the selected control's own label even when tooltips are disabled.
            /// </summary>
            public static void Postfix(GuideButton __instance)
            {
                HookLedger.MarkFired(typeof(GuideButtonSelectPatch));
                string text = Label(__instance);
                if (text.Length != 0) ScreenReader.SayQueued(text);
            }
        }

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.EnableTooltip))]
        public static class EnableTooltipPatch
        {
            /// <summary>
            /// Announces tooltip text when the game enables a tooltip (e.g. GridItem "Coming Up Next").
            /// </summary>
            public static void Postfix(bool __0)
            {
                HookLedger.MarkFired(typeof(EnableTooltipPatch));
                if (!__0) return;

                AnnounceCurrentTooltip();
            }
        }

        private static void AnnounceCurrentTooltip()
        {
            if (GameManager.instance == null) return;

            var tooltipText = GameManager.instance.buttonTooltipText;
            if (tooltipText == null || tooltipText.textField == null) return;

            string text = tooltipText.textField.text;
            if (string.IsNullOrEmpty(text) || text == _lastTooltip) return;

            _lastTooltip = text;
            ScreenReader.Say(text);
            DebugLogger.Log(LogCategory.Handler, "TooltipHandler", $"Tooltip: {text}");
        }
    }
}
