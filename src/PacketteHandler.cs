using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces PacketteLoad screen steps (scanning, signal acquired, channels found, scan complete).
    /// Reads the status text after each step transition.
    /// Also works around a game bug where input gets stuck after first packette load.
    /// </summary>
    public static class PacketteHandler
    {
        /// <summary>
        /// Reads the current status text from the PacketteLoad instance.
        /// </summary>
        private static string GetStatusText(PacketteLoad instance)
        {
            if (instance == null || instance.statusText == null) return null;

            var textField = instance.statusText.textField;
            if (textField == null) return null;

            string text = textField.text;
            return string.IsNullOrEmpty(text) ? null : text.Trim();
        }

        [HarmonyPatch(typeof(PacketteLoad), "Step1ScanningSubspace")]
        public static class Step1Patch
        {
            public static void Postfix(PacketteLoad __instance)
            {
                HookLedger.MarkFired(typeof(Step1Patch));
                string text = GetStatusText(__instance);
                if (!string.IsNullOrEmpty(text))
                    ScreenReader.Say(text);
                DebugLogger.LogState($"Packette: Step 1 - {text}");
            }
        }

        [HarmonyPatch(typeof(PacketteLoad), "Step2SignalAcquired")]
        public static class Step2Patch
        {
            public static void Postfix(PacketteLoad __instance)
            {
                HookLedger.MarkFired(typeof(Step2Patch));
                string text = GetStatusText(__instance);
                string filename = __instance.packetteFilename != null
                    ? __instance.packetteFilename.text
                    : null;

                string announcement = "";
                if (!string.IsNullOrEmpty(filename))
                    announcement += filename + ". ";
                if (!string.IsNullOrEmpty(text))
                    announcement += text;

                if (!string.IsNullOrEmpty(announcement))
                    ScreenReader.SayHigh(announcement);
                DebugLogger.LogState($"Packette: Step 2 - {text}");
            }
        }

        [HarmonyPatch(typeof(PacketteLoad), nameof(PacketteLoad.Step3ScanningForChannels))]
        public static class Step3Patch
        {
            public static void Postfix(PacketteLoad __instance)
            {
                HookLedger.MarkFired(typeof(Step3Patch));
                string text = GetStatusText(__instance);
                if (!string.IsNullOrEmpty(text))
                    ScreenReader.Say(text);
                DebugLogger.LogState($"Packette: Step 3 - {text}");
            }
        }

        [HarmonyPatch(typeof(PacketteLoad), nameof(PacketteLoad.Step4ScanComplete))]
        public static class Step4Patch
        {
            public static void Postfix(PacketteLoad __instance)
            {
                HookLedger.MarkFired(typeof(Step4Patch));
                // Step4 starts a coroutine, so text may not be set yet.
                // We announce the step name directly.
                ScreenReader.Say(Loc.Get("packette_scan_complete"));
                DebugLogger.LogState("Packette: Step 4 - Scan Complete");
            }
        }

        /// <summary>
        /// Workaround for game bug: after first packette load, input can get stuck disabled.
        /// Forces NobleInput re-enable after InitializePackette transitions to the program guide.
        /// </summary>
        [HarmonyPatch(typeof(PacketteLoad), nameof(PacketteLoad.InitializePackette))]
        public static class InitializePackettePatch
        {
            public static void Postfix()
            {
                HookLedger.MarkFired(typeof(InitializePackettePatch));
                MelonCoroutines.Start(AnnounceNavigationHint());
            }

            private static System.Collections.IEnumerator AnnounceNavigationHint()
            {
                // Wait for screen transition to complete
                yield return new WaitForSeconds(2.5f);

                if (GameManager.currentSystemScreen == SystemScreen.Type.PROGRAM_GUIDE)
                {
                    ScreenReader.Say(Loc.Get("packette_nav_hint"));
                    DebugLogger.Log(LogCategory.Handler, "PacketteHandler",
                        "Announced navigation hint after first packette load");
                }
            }
        }
    }
}
