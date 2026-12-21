using System;
using System.Collections.Generic;
using HarmonyLib;
using NobleRobot;
using TMPro;
using UnityEngine;
using Screen = SystemScreen.Type;

namespace BlippoAccess
{
    // Observe the text the native UI has already published. Never generate a debug report.
    internal static class DeveloperReadouts
    {
        private readonly struct Publication
        {
            private readonly GameManager _game;
            private readonly WeeklyListingsObject _listing;
            private readonly WeakReference<string> _publishedText;
            internal readonly MonoBehaviour Owner;
            internal readonly TMP_Text Text;
            internal readonly int Frame;

            internal Publication(GameManager game, WeeklyListingsObject listing, MonoBehaviour owner, TMP_Text text, string value)
            {
                _game = game;
                _listing = listing;
                Owner = owner;
                Text = text;
                Frame = Time.frameCount;
                // Detect repaints without keeping a second, long-lived copy of the diagnostic text.
                _publishedText = new WeakReference<string>(value);
            }

            internal string Read(WeeklyListingsObject listing)
            {
                if (listing == null || _listing != listing || _game == null || _game != GameManager.instance
                    || Owner == null || !Owner.isActiveAndEnabled || Text == null || !Text.isActiveAndEnabled
                    || !_publishedText.TryGetTarget(out var published)) return null;
                var current = Text.text;
                return string.Equals(current, published, StringComparison.Ordinal) ? current : null;
            }
        }

        private static Publication _menu, _overlay;
        private static LocalizedText _menuNote;

        internal static void Reset()
        {
            _menu = _overlay = default;
            _menuNote = null;
        }

        private static SystemScreen CurrentScreen(Screen screen)
        {
            if (screen != GameManager.currentSystemScreen || screen == Screen.SIGNAL_LOSS || screen == Screen.CREDITS
                || SignalLoss.up || CreditsHandler.IsActive || GameManager.instance == null) return null;
            var shelf = Bookshelf.instance;
            return shelf != null && shelf.systemScreens != null && shelf.systemScreens.TryGetValue(screen, out var owner)
                && owner != null && owner.screenEnabled && owner.isActiveAndEnabled ? owner : null;
        }

        // The native loader may assign the next listing before committing the loaded/current week.
        private static WeeklyListingsObject LoadedListing()
        {
            var listing = GameManager.currentListingsObject;
            if (listing == null || ViewerData_v1.current is null) return null;
            var week = GameManager.currentWeek;
            return week == listing.week && week == GameManager.currentLoadedVideos ? listing : null;
        }

        private static Publication Observe(MonoBehaviour owner, TMP_Text text)
        {
            var listing = LoadedListing();
            var game = GameManager.instance;
            if (listing == null || game == null || owner == null || !owner.isActiveAndEnabled
                || text == null || !text.isActiveAndEnabled) return default;
            var value = text.text;
            return string.IsNullOrWhiteSpace(value) ? default : new Publication(game, listing, owner, text, value);
        }

        private static bool IsOverlayVisible(GameManager game) => game != null && game.debugInfoPanel != null
            && game.debugInfoPanel.activeInHierarchy;

        private static DebugInfoPanel VisibleOverlay()
        {
            var game = GameManager.instance;
            if (!IsOverlayVisible(game)) return null;
            var overlay = game.debugInfoPanel.GetComponent<DebugInfoPanel>();
            return overlay != null && overlay.isActiveAndEnabled ? overlay : null;
        }

        // Native Update and the mod's Update can arrive in either order. The caller waits
        // until LateUpdate for the overlay and accepts only this frame's publication.
        internal static bool HasVisibleOverlay(Screen screen) => CurrentScreen(screen) != null && VisibleOverlay() != null;

        internal static string Read(Screen screen)
        {
            if (_menu.Owner == null && _overlay.Owner == null) return null;
            var owner = CurrentScreen(screen);
            if (owner == null) return null;
            var listing = LoadedListing();
            if (owner is ControlMenu control && _menu.Owner is DebugMenu debug && debug != null
                && debug.controlMenu == control && control.currentSubmenu != null && control.currentSubmenu.isActiveAndEnabled
                && control.currentSubmenu.gameObject == debug.gameObject && _menuNote != null && _menuNote.isActiveAndEnabled
                && _menuNote.textField == _menu.Text && !string.IsNullOrWhiteSpace(_menuNote.overrideString))
            {
                var note = DeveloperText(_menu.Read(listing));
                if (note != null) return Loc.Get("progress_developer_menu", note);
            }
            if (_overlay.Frame != Time.frameCount || VisibleOverlay() != _overlay.Owner) return null;
            var text = DeveloperText(_overlay.Read(listing));
            return text != null ? Loc.Get("progress_developer_panel", text) : null;
        }

        private static string DeveloperText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var lines = new List<string>();
            foreach (var raw in UiText.StripMarkup(text).Split('\n'))
            {
                var line = UiText.Clean(raw);
                if (!UiText.IsDecorative(line)) lines.Add(line == "-- OR --" ? "OR" : line);
            }
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        [HarmonyPatch(typeof(DebugMenu), "OnEnable", new Type[0])]
        public static class DebugMenuPublishPatch
        {
            public static void Postfix(DebugMenu __instance, LocalizedText ___watchData)
            {
                HookLedger.MarkFired(typeof(DebugMenuPublishPatch));
                _menuNote = ___watchData;
                _menu = ___watchData != null && ___watchData.isActiveAndEnabled && !string.IsNullOrWhiteSpace(___watchData.overrideString)
                    ? Observe(__instance, ___watchData.textField) : default;
            }
        }

        [HarmonyPatch(typeof(DebugMenu), "OnDisable", new Type[0])]
        public static class DebugMenuRetirePatch
        {
            public static void Prefix(DebugMenu __instance)
            {
                HookLedger.MarkFired(typeof(DebugMenuRetirePatch));
                if (_menu.Owner != __instance) return;
                _menu = default;
                _menuNote = null;
            }
        }

        [HarmonyPatch(typeof(DebugInfoPanel), "Update", new Type[0])]
        public static class DebugOverlayPublishPatch
        {
            public static void Postfix(DebugInfoPanel __instance, TMP_Text ___text)
            {
                var game = GameManager.instance;
                if (game == null || game.debugInfoPanel != __instance.gameObject) return;
                if (_overlay.Owner != __instance) HookLedger.MarkFired(typeof(DebugOverlayPublishPatch));
                _overlay = Observe(__instance, ___text);
            }
        }

        // A hide/show can follow the panel's native Update in the same frame. Retire that
        // publication so F2 cannot replay it on a newly opened visit.
        [HarmonyPatch(typeof(GameManager), "Update", new Type[0])]
        public static class DebugOverlayTogglePatch
        {
            public static void Prefix(GameManager __instance, out bool __state) => __state = IsOverlayVisible(__instance);

            public static void Postfix(GameManager __instance, bool __state)
            {
                if (__instance != GameManager.instance || __state == IsOverlayVisible(__instance)) return;
                HookLedger.MarkFired(typeof(DebugOverlayTogglePatch));
                _overlay = default;
            }
        }
    }
}
