using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces tooltips shown by GuideButton and GridItem elements.
    /// Hooks into GameManager.EnableTooltip and GuideButton.OnSelect.
    /// </summary>
    public static class TooltipHandler
    {
        private static string _lastTooltip = "";

        [HarmonyPatch(typeof(GuideButton), "OnSelect")]
        public static class GuideButtonSelectPatch
        {
            /// <summary>
            /// Announces the tooltip text when a GuideButton is selected, if tooltips are enabled.
            /// </summary>
            public static void Postfix(GuideButton __instance)
            {
                HookLedger.MarkFired(typeof(GuideButtonSelectPatch));
                if (!ViewerData_v1.current.showTooltips) return;
                if (GameManager.instance == null) return;

                AnnounceCurrentTooltip();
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
