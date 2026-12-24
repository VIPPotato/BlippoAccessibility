using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Announces video captions via screen reader when they appear.
    /// Compare the typed line with the game's localized target, including any
    /// authored spaces. A line divisible by the typewriter step can finish twice.
    /// </summary>
    public static class CaptionHandler
    {
        private static readonly System.Reflection.FieldInfo CurrentCue = AccessTools.Field(typeof(VideoCaptions), "currentCaption");
        private static readonly System.Reflection.FieldInfo CompleteText = AccessTools.Field(typeof(VideoCaptions), "captionText");
        private static readonly System.Reflection.FieldInfo CharactersTyped = AccessTools.Field(typeof(VideoCaptions), "characterCount");
        private static VideoCaptions _source;
        private static object _cue;

        internal static void Reset()
        {
            _source = null;
            _cue = null;
        }

        private static bool Visible(VideoCaptions source)
        {
            if (!source.isActiveAndEnabled || !source.textField.isActiveAndEnabled || SignalLoss.up
                || CreditsHandler.IsActive || source.captionGameObject == null || !source.captionGameObject.activeInHierarchy)
                return false;
            if (GameManager.currentSystemScreen == SystemScreen.Type.PROGRAM_GUIDE)
                return source.GetComponentInParent<ProgramGuide>() != null;
            return GameManager.currentSystemScreen == SystemScreen.Type.BROADCAST_DISPLAY
                && GameManager.instance != null && GameManager.instance.broadcastDisplay != null
                && source == GameManager.instance.broadcastDisplay.videoCaptions;
        }

        [HarmonyPatch(typeof(VideoCaptions), "SetText")]
        public static class SetTextPatch
        {
            public static void Postfix(VideoCaptions __instance)
            {
                HookLedger.MarkFired(typeof(SetTextPatch));
                if (__instance == null || __instance.textField == null) return;
                string text = __instance.textField.text;
                if (string.IsNullOrEmpty(text))
                {
                    if (__instance == _source) Reset();
                    return;
                }
                if (!Visible(__instance)) return;
                string complete = CompleteText?.GetValue(__instance) as string;
                // Padding can already equal the target if the cue ends in authored spaces.
                if (complete != text || !(CharactersTyped?.GetValue(__instance) is int typed)
                    || typed < complete.Length) return;
                string trimmed = text.Trim();
                if (trimmed.Length == 0) return;

                object cue = CurrentCue?.GetValue(__instance);
                if (cue == null || (__instance == _source && ReferenceEquals(cue, _cue))) return;
                _cue = cue;
                _source = __instance;
                ScreenReader.SayDistinct(trimmed);
                DebugLogger.Log(LogCategory.Handler, "CaptionHandler", $"Caption: {trimmed}");
            }
        }
    }
}
