using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BlippoAccess
{
    /// <summary>
    /// Announces submenu titles and focused rows. The Control Menu also reads native
    /// setting values and reviews the current row or note page without moving focus.
    /// </summary>
    public static class MenuHandler
    {
        private const float PendingWindowSeconds = 0.5f;

        // The existing menu announcements outside Control Menu keep their own state.
        private static string _lastSubmenuTitle = "";
        private static string _lastButtonText = "";
        private static string _pendingSubmenuTitle;
        private static float _pendingSubmenuExpiresAt;

        private static Submenu _controlPage;
        private static MenuButton _lastControlRow;
        private static string _lastControlSpeech;
        private static string _pendingControlTitle;
        private static float _controlTitleExpiresAt;
        private static string _notesText;
        private static Func<bool> _notesOwner;

        internal static void Reset()
        {
            _controlPage = null;
            _lastControlRow = null;
            _lastControlSpeech = _pendingControlTitle = _notesText = null;
            _notesOwner = null;
        }

        private static ControlMenu FindControlMenu()
        {
            var bookshelf = Bookshelf.instance;
            return bookshelf != null && bookshelf.systemScreens != null
                && bookshelf.systemScreens.TryGetValue(SystemScreen.Type.CONTROL_MENU, out var screen)
                ? screen as ControlMenu : null;
        }

        private static bool IsControlMenuRoute(Submenu page)
        {
            if (GameManager.currentSystemScreen == SystemScreen.Type.CONTROL_MENU) return true;
            if (page == null) return false;
            // Delayed callbacks from registered Control Menu pages do not fall back
            // to ordinary menu speech after a screen change.
            if (page.GetComponent<DebugMenu>() != null) return true;
            var menu = FindControlMenu();
            return menu != null && (page == menu.currentSubmenu || page == menu.mainMenu
                || (menu.submenus != null && menu.submenus.ContainsValue(page)));
        }

        private static Submenu VisibleControlPage()
        {
            if (GameManager.currentSystemScreen != SystemScreen.Type.CONTROL_MENU
                || SignalLoss.up || Credits.creditsActive) return null;
            var menu = FindControlMenu();
            if (menu == null || !menu.isActiveAndEnabled || !menu.screenEnabled) return null;
            var page = menu.currentSubmenu;
            return page != null && page.isActiveAndEnabled ? page : null;
        }

        private static void BeginControlPage(Submenu page)
        {
            Reset();
            _controlPage = page;
            _pendingSubmenuTitle = null;
            ScreenReader.ResetContext();
        }

        private static bool IsUsableRow(MenuButton row, Submenu page) =>
            row != null && row.isActiveAndEnabled && row.button != null
            && row.button.isActiveAndEnabled && row.button.interactable
            && row.GetComponentInParent<Submenu>() == page;

        private static MenuButton FocusedRow(Submenu page)
        {
            var selection = EventSystem.current?.currentSelectedGameObject;
            if (selection == null || !selection.activeInHierarchy) return null;
            var row = selection.GetComponentInParent<MenuButton>();
            return IsUsableRow(row, page) ? row : null;
        }

        internal static void PrepareReview()
        {
            var page = VisibleControlPage();
            if (page == null) return;
            if (page != _controlPage) BeginControlPage(page);

            var row = FocusedRow(page);
            // Note pages own review even when a navigation button has focus. A
            // destructive choice can always be reviewed with its own warning.
            if (!DeletesSave(row) && UseNotes(page, ReadNotes(page))) return;

            ScreenReader.SetReadableText(row == null ? null : DescribeControlRow(row, out _),
                () => _controlPage == page && VisibleControlPage() == page && FocusedRow(page) == row);
        }

        private static bool UseNotes(Submenu page, string notes)
        {
            if (string.IsNullOrEmpty(notes)) return false;
            if (_notesOwner == null || _notesText != notes)
            {
                _notesText = notes;
                _notesOwner = () => _controlPage == page && VisibleControlPage() == page;
            }
            ScreenReader.UseReadableSnapshot(notes, _notesOwner);
            return true;
        }

        /// <summary>Flushes a submenu title if no first row arrived to carry it.</summary>
        public static void Update()
        {
            if (_pendingControlTitle != null)
            {
                if (VisibleControlPage() != _controlPage) _pendingControlTitle = null;
                else if (Time.realtimeSinceStartup >= _controlTitleExpiresAt)
                {
                    string title = _pendingControlTitle;
                    _pendingControlTitle = null;
                    ScreenReader.SayQueued(title);
                    DebugLogger.LogState($"Submenu (fallback): {title}");
                }
            }

            if (_pendingSubmenuTitle != null && Time.realtimeSinceStartup >= _pendingSubmenuExpiresAt)
            {
                string title = _pendingSubmenuTitle;
                _pendingSubmenuTitle = null;
                if (GameManager.currentSystemScreen == SystemScreen.Type.CONTROL_MENU) return;
                ScreenReader.SayQueued(title);
                DebugLogger.LogState($"Submenu (fallback): {title}");
            }
        }

        private static string JoinAnnouncement(string first, string second) =>
            string.IsNullOrEmpty(first) ? second : string.IsNullOrEmpty(second) ? first : first + ". " + second;

        private static string ControlRowText(MenuButton row)
        {
            var localized = row.localizedText;
            string label = localized == null ? "" : UiText.Clean(localized.cachedText);
            if (label.Length == 0 && localized != null && localized.textField != null)
                label = UiText.Clean(localized.textField.text);
            if (label.Length == 0)
            {
                var labels = new List<string>();
                foreach (var field in row.GetComponentsInChildren<TMP_Text>())
                {
                    if (field == null || !field.enabled || field == row.numberText
                        || field.GetComponentInParent<MenuNote>() != null
                        || (row.valueLocalizedText != null && field == row.valueLocalizedText.textField)) continue;
                    string text = UiText.Clean(field.text);
                    if (!UiText.IsDecorative(text) && !labels.Contains(text)) labels.Add(text);
                }
                label = string.Join(", ", labels);
            }
            string value = MenuValueReader.GetSpokenValue(row);
            return label.Length == 0 ? value : value.Length == 0 ? label : $"{label}, {value}";
        }

        // Inspect the persistent action rather than guessing from the label/number.
        // Never invoke the event or the target callback from speech or review.
        private static bool DeletesSave(MenuButton row)
        {
            if (row == null || row.button == null) return false;
            var click = row.button.onClick;
            if (click == null) return false;
            for (int i = 0; i < click.GetPersistentEventCount(); i++)
                if (click.GetPersistentMethodName(i) == nameof(GameManager.FactoryReset)
                    && click.GetPersistentTarget(i) is GameManager target && target != null) return true;
            return false;
        }

        private static string DescribeControlRow(MenuButton row, out string text)
        {
            bool destructive = DeletesSave(row);
            text = ControlRowText(row);
            if (text.Length == 0 && destructive) text = Loc.Get("reset_action");
            if (text.Length == 0) return null;
            if (row.selected != null && row.selected.isActiveAndEnabled)
                text = Loc.Get("menu_current", text);
            string number = row.numberText == null ? "" : UiText.Clean(row.numberText.text);
            string announcement = number.Length == 0 ? text : $"{number}, {text}";
            return destructive ? Loc.Get("reset_confirm", announcement) : announcement;
        }

        // Viewer Activity and Packette Log populate native MenuNote values before
        // Reveal. Read only the current page; never use prefab value placeholders.
        private static string ReadNotes(Submenu page)
        {
            // The developer page's MenuNote is a diagnostic payload, not a note
            // for ordinary speech, review, logging or history.
            if (page.GetComponent<DebugMenu>() != null) return null;
            var lines = new List<string>();
            foreach (var note in page.GetComponentsInChildren<MenuNote>())
            {
                if (note == null || note.GetComponentInParent<Submenu>() != page
                    || note.GetComponentInParent<DebugMenu>() != null || note.localizedText == null) continue;
                var label = note.localizedText.textField;
                if (label == null || !label.isActiveAndEnabled) continue;
                string name = UiText.Clean(label.text);
                if (name.Length == 0) continue;
                var field = note.valueLocalizedText;
                string value = field != null && field.textField != null && field.textField.isActiveAndEnabled
                    ? UiText.Clean(field.overrideString) : "";
                lines.Add(value.Length == 0 ? name : Loc.Get("menu_note_value", name, value));
            }
            return string.Join("\n", lines);
        }

        private static void RevealControlPage(Submenu page)
        {
            if (page == null || page != VisibleControlPage()) return;
            if (page != _controlPage) BeginControlPage(page);
            var heading = page.menuTitleLocalizedText;
            string title = heading != null && heading.textField != null ? UiText.Clean(heading.textField.text) : "";
            if (title.Length == 0) title = UiText.Clean(page.title);

            string notes = ReadNotes(page);
            string warning = null;
            if (page.menuButtons != null)
                foreach (var row in page.menuButtons.Values)
                    if (IsUsableRow(row, page) && DeletesSave(row))
                    {
                        warning = Loc.Get("reset_warning");
                        break;
                    }
            if (UseNotes(page, notes) || warning != null)
            {
                ScreenReader.SayQueued(JoinAnnouncement(JoinAnnouncement(title, warning), notes));
                return;
            }

            if (title.Length == 0) return;
            _pendingControlTitle = title;
            _controlTitleExpiresAt = Time.realtimeSinceStartup + PendingWindowSeconds;
        }

        private static void AnnounceControlRow(MenuButton row, Submenu page)
        {
            if (page == null || page != VisibleControlPage() || !IsUsableRow(row, page)) return;
            if (page != _controlPage) BeginControlPage(page);
            string announcement = DescribeControlRow(row, out var text);
            if (string.IsNullOrEmpty(announcement)) return;
            if (_pendingControlTitle == null && row == _lastControlRow && announcement == _lastControlSpeech) return;
            _lastControlRow = row;
            _lastControlSpeech = announcement;
            string title = _pendingControlTitle;
            _pendingControlTitle = null;
            if (!string.Equals(title, text, StringComparison.OrdinalIgnoreCase))
                announcement = JoinAnnouncement(title, announcement);
            ScreenReader.SayQueued(announcement);
            DebugLogger.Log(LogCategory.Handler, "MenuHandler", $"Button: {announcement}");
        }

        // Legacy submenu and row speech outside Control Menu.
        private static string GetButtonText(MenuButton button)
        {
            if (button == null) return null;

            var texts = button.GetComponentsInChildren<TMP_Text>(true);
            if (texts == null || texts.Length == 0) return null;

            string result = "";
            foreach (var text in texts)
            {
                if (text == null || text == button.numberText) continue;
                string content = text.text;
                if (string.IsNullOrEmpty(content)) continue;
                if (result.Length > 0) result += ", ";
                result += content.Trim();
            }

            return string.IsNullOrEmpty(result) ? null : result;
        }

        private static bool IsSubmenuHeaderEcho(string title, string buttonText)
        {
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(buttonText)) return false;
            string a = title.Trim().ToLowerInvariant();
            string b = buttonText.Trim().ToLowerInvariant();
            if (a.Length == 0 || b.Length == 0) return false;
            return a == b || a.Contains(b) || b.Contains(a);
        }

        [HarmonyPatch(typeof(Submenu), nameof(Submenu.Reveal))]
        public static class SubmenuRevealPatch
        {
            public static void Prefix(Submenu __instance)
            {
                if (__instance != null && __instance == VisibleControlPage()) BeginControlPage(__instance);
            }

            public static void Postfix(Submenu __instance)
            {
                HookLedger.MarkFired(typeof(SubmenuRevealPatch));
                if (IsControlMenuRoute(__instance))
                {
                    RevealControlPage(__instance);
                    return;
                }
                string title = __instance.title;
                if (string.IsNullOrEmpty(title) && __instance.menuTitleLocalizedText != null
                    && __instance.menuTitleLocalizedText.textField != null)
                {
                    title = __instance.menuTitleLocalizedText.textField.text;
                }

                if (string.IsNullOrEmpty(title) || title == _lastSubmenuTitle) return;

                _lastSubmenuTitle = title;
                _pendingSubmenuTitle = title;
                _pendingSubmenuExpiresAt = Time.realtimeSinceStartup + PendingWindowSeconds;
                DebugLogger.LogState($"Submenu (pending): {title}");
            }
        }

        [HarmonyPatch(typeof(ControlMenu), nameof(ControlMenu.ChangeSettingHandler))]
        public static class ControlMenuChangeSettingPatch
        {
            // The native parameter names begin with __, which Harmony reserves.
            // Read the applied row and index positionally, after the game changes them.
            public static void Postfix(MenuButton __0, int __1)
            {
                HookLedger.MarkFired(typeof(ControlMenuChangeSettingPatch));
                MenuValueReader.RecordValue(__0, __1);
            }
        }

        [HarmonyPatch(typeof(MenuButton), nameof(MenuButton.Select))]
        public static class MenuButtonSelectPatch
        {
            public static void Postfix(MenuButton __instance)
            {
                HookLedger.MarkFired(typeof(MenuButtonSelectPatch));
                var page = __instance == null ? null : __instance.GetComponentInParent<Submenu>();
                if (IsControlMenuRoute(page))
                {
                    AnnounceControlRow(__instance, page);
                    return;
                }
                string text = GetButtonText(__instance);
                if (string.IsNullOrEmpty(text)) return;

                bool hadPendingTitle = _pendingSubmenuTitle != null;
                if (text == _lastButtonText && !hadPendingTitle) return;
                _lastButtonText = text;

                string number = __instance.numberText != null ? __instance.numberText.text : "";
                string announcement = string.IsNullOrEmpty(number)
                    ? text
                    : $"{number}, {text}";

                if (hadPendingTitle)
                {
                    string title = _pendingSubmenuTitle;
                    _pendingSubmenuTitle = null;
                    if (!IsSubmenuHeaderEcho(title, text))
                    {
                        announcement = $"{title}. {announcement}";
                    }
                    // Echo case: drop the title, speak only the button.
                }

                ScreenReader.SayQueued(announcement);
                DebugLogger.Log(LogCategory.Handler, "MenuHandler", $"Button: {announcement}");
            }
        }
    }
}
