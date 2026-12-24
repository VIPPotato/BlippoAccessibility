using NobleRobot;
using TMPro;
using UnityEngine.EventSystems;
using Screen = SystemScreen.Type;

namespace BlippoAccess
{
    // F2 describes native presentation without asking the game to reveal anything.
    internal static class PacketteReadouts
    {
        private static SystemScreen CurrentScreen(Screen screen)
        {
            if (screen != GameManager.currentSystemScreen || screen == Screen.SIGNAL_LOSS || screen == Screen.CREDITS
                || SignalLoss.up || CreditsHandler.IsActive || GameManager.instance == null) return null;
            var shelf = Bookshelf.instance;
            return shelf != null && shelf.systemScreens != null && shelf.systemScreens.TryGetValue(screen, out var owner)
                && owner != null && owner.screenEnabled && owner.isActiveAndEnabled ? owner : null;
        }

        internal static string Read(Screen screen)
        {
            if (screen == Screen.PACKETTE_LOAD) return PacketteHandler.ReadVisibleContext();
            if (screen != Screen.CONTROL_MENU && screen != Screen.MESSAGES) return null;
            var owner = CurrentScreen(screen);
            MenuScreen menu = screen == Screen.CONTROL_MENU ? owner as ControlMenu : owner as Messages;
            var submenu = menu == null ? null : menu.currentSubmenu;
            if (submenu == null || !submenu.isActiveAndEnabled) return null;

            if (screen == Screen.MESSAGES)
            {
                // The inbox and message body keep their own review. The load control exists
                // here only once the native message has been opened and populated.
                var message = submenu.GetComponent<MessageDisplay>();
                var button = message != null && message.isActiveAndEnabled && message.submenu == submenu
                    ? message.loadPacketteButton : null;
                if (button != null && button.isActiveAndEnabled && button.GetComponentInParent<Submenu>() == submenu
                    && button.button != null && button.button.isActiveAndEnabled)
                {
                    var value = Visible(button.valueLocalizedText);
                    if (value != null)
                    {
                        var label = Visible(button.localizedText);
                        return label != null ? Loc.Get("menu_note_value", label, value) : value;
                    }
                }
                return null;
            }

            foreach (var item in submenu.GetComponentsInChildren<SubmenuPacketteItem>())
            {
                if (item == null || !item.isActiveAndEnabled || item.GetComponentInParent<Submenu>() != submenu
                    || (!item.currentRatherThanSelected && GameManager.selectedPackette < 1)) continue;
                var label = Visible(item.localizedText);
                if (label != null) return label;
            }
            return ReadArchiveRow(submenu);
        }

        private static string ReadArchiveRow(Submenu submenu)
        {
            var focus = EventSystem.current?.currentSelectedGameObject;
            if (focus == null || !focus.activeInHierarchy) return null;
            var entry = focus.GetComponentInParent<PacketteButton>();
            var row = entry != null && entry.isActiveAndEnabled ? entry.menuButton : null;
            if (row == null || !row.isActiveAndEnabled || row.GetComponentInParent<Submenu>() != submenu
                || row.button == null || !row.button.isActiveAndEnabled || !row.button.interactable) return null;

            // In level1 the archive labels are authored TMP children, with no localizedText
            // reference on MenuButton. The number and current marker are separate fields.
            var node = row.transform.Find("Elements/Text");
            var label = Visible(node != null ? node.GetComponent<TMP_Text>() : null);
            if (label == null) return null;
            var number = Visible(row.numberText);
            if (number != null) label = Loc.Get("progress_archive_row", number, label);
            return row.selected != null && row.selected.isActiveAndEnabled ? Loc.Get("menu_current", label) : label;
        }

        private static string Visible(LocalizedText field) => field != null && field.isActiveAndEnabled ? Visible(field.textField) : null;

        private static string Visible(TMP_Text field)
        {
            if (field == null || !field.isActiveAndEnabled) return null;
            var text = UiText.Clean(field.text);
            return text.Length == 0 || text == "???" ? null : text;
        }
    }
}
