using System;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces PacketteLoad screen steps (scanning, signal acquired, channels found, scan complete).
    /// Reads the status text after each step transition.
    /// Leaves the game's input and first-run save handling alone.
    /// </summary>
    public static class PacketteHandler
    {
        private static PacketteLoad _unpacking;
        private static int _visit;
        private static ReviewSnapshot _review;

        private sealed class ReviewSnapshot
        {
            internal readonly PacketteLoad Screen;
            internal readonly string Text;

            internal ReviewSnapshot(PacketteLoad screen, string text)
            {
                Screen = screen;
                Text = text;
            }

            internal bool IsCurrent() => _review == this && CurrentScan() == Screen;
        }

        internal static void Reset()
        {
            _unpacking = null;
            _review = null;
            _visit++;
        }

        private static bool IsCurrent(PacketteLoad scan) => scan != null && CurrentScan() == scan;

        private static bool Ready(PacketteLoad scan) => scan.step == PacketteLoad.Step.SCAN_COMPLETE
            && scan.buttonsLoadPackette != null && scan.buttonsLoadPackette.activeInHierarchy;

        private static PacketteLoad CurrentScan()
        {
            if (GameManager.currentSystemScreen != SystemScreen.Type.PACKETTE_LOAD
                || SignalLoss.up || CreditsHandler.IsActive) return null;
            var bookshelf = Bookshelf.instance;
            if (bookshelf == null || bookshelf.systemScreens == null
                || !bookshelf.systemScreens.TryGetValue(SystemScreen.Type.PACKETTE_LOAD, out var screen)) return null;
            var scan = screen as PacketteLoad;
            return scan != null && scan.screenEnabled && scan.isActiveAndEnabled ? scan : null;
        }

        internal static void PrepareReview()
        {
            var scan = CurrentScan();
            if (scan == null) { _review = null; return; }
            string status = ReviewStatus(scan);
            string filename = VisibleText(scan.packetteFilename);
            string text = status.Length == 0 ? filename : filename.Length == 0 ? status : status + "\n" + filename;
            if (_review == null || _review.Screen != scan || _review.Text != text)
                _review = new ReviewSnapshot(scan, text);
            ScreenReader.UseReadableSnapshot(_review.Text, _review.IsCurrent);
        }

        private static string VisibleText(TMP_Text text) =>
            text != null && text.isActiveAndEnabled ? UiText.Clean(text.text) : string.Empty;

        internal static string ReadVisibleContext()
        {
            var scan = CurrentScan();
            if (scan == null) return null;
            string status = ReviewStatus(scan);
            string filename = VisibleText(scan.packetteFilename);
            if (status.Length == 0) return filename.Length == 0 ? null : filename;
            if (filename.Length == 0) return status;
            return ".!?…。！？".IndexOf(status[status.Length - 1]) >= 0 ? status + " " + filename
                : Loc.Get("current_screen_detail", status, filename);
        }

        private static string ReviewStatus(PacketteLoad scan)
        {
            var status = scan.statusText;
            if (status == null || (scan.scanComplete != null && status.localizedStringObject == scan.scanComplete
                && !Ready(scan))) return string.Empty;

            // Read the live line; the scan also changes it between the step callbacks.
            // Ignore the game's animated dot suffix so its redraws don't reset review.
            string text = VisibleText(status.textField);
            string suffix = status.append;
            if (!string.IsNullOrEmpty(suffix) && suffix.Trim('.').Length == 0
                && text.EndsWith(suffix, StringComparison.Ordinal))
                return text.Substring(0, text.Length - suffix.Length).TrimEnd();
            return text;
        }

        // Step4ScanCompleteCoroutine may yield until assetsLoaded. The completion
        // text and OK button only become available after the coroutine resumes.
        internal static void Update()
        {
            var scan = _unpacking;
            if (scan == null) return;
            if (!IsCurrent(scan)) { Reset(); return; }
            if (!Ready(scan)) return;
            _unpacking = null;
            ScreenReader.Say(GetStatusText(scan) ?? Loc.Get("packette_scan_complete"));
        }

        /// <summary>
        /// Reads the current status text from the PacketteLoad instance.
        /// </summary>
        private static string GetStatusText(PacketteLoad instance)
        {
            var status = instance.statusText;
            string text = status == null ? string.Empty : VisibleText(status.textField);
            return text.Length == 0 ? null : text;
        }

        [HarmonyPatch(typeof(PacketteLoad), "Step1ScanningSubspace")]
        public static class Step1Patch
        {
            public static void Postfix(PacketteLoad __instance)
            {
                HookLedger.MarkFired(typeof(Step1Patch));
                if (!IsCurrent(__instance)) return;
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
                if (!IsCurrent(__instance)) return;
                string text = GetStatusText(__instance);
                string filename = VisibleText(__instance.packetteFilename);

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
                if (!IsCurrent(__instance)) return;
                _unpacking = null;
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
                if (!IsCurrent(__instance)) return;
                _unpacking = __instance;
                Update();
                if (_unpacking != null) ScreenReader.Say(ReviewStatus(__instance));
            }
        }

        /// <summary>
        /// Offer a guide navigation hint only on the visit that followed this load.
        /// </summary>
        [HarmonyPatch(typeof(PacketteLoad), nameof(PacketteLoad.InitializePackette))]
        public static class InitializePackettePatch
        {
            public static void Postfix()
            {
                HookLedger.MarkFired(typeof(InitializePackettePatch));
                MelonCoroutines.Start(AnnounceNavigationHint(_visit));
            }

            private static System.Collections.IEnumerator AnnounceNavigationHint(int visit)
            {
                // Wait for screen transition to complete
                yield return new WaitForSeconds(2.5f);

                if (_visit == visit && GameManager.currentSystemScreen == SystemScreen.Type.PROGRAM_GUIDE
                    && !SignalLoss.up && !CreditsHandler.IsActive)
                {
                    ScreenReader.Say(Loc.Get("packette_nav_hint"));
                    DebugLogger.Log(LogCategory.Handler, "PacketteHandler",
                        "Announced navigation hint after first packette load");
                }
            }
        }
    }
}
