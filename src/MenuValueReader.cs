using System.Collections.Generic;

namespace BlippoAccess
{
    /// <summary>Reads the value the game applied to a native settings row.</summary>
    internal static class MenuValueReader
    {
        // ControlMenu.ChangeSettingHandler is called for the initial settings display
        // and for subsequent changes. Its positional arguments identify the exact row
        // and value. The row object's ID is only valid for the lifetime of the scene.
        private static readonly Dictionary<int, int> _valueIndexByRow = new Dictionary<int, int>();

        internal static void RecordValue(MenuButton row, int valueIndex)
        {
            if (row != null && row.gameObject != null)
                _valueIndexByRow[row.gameObject.GetInstanceID()] = valueIndex;
        }

        internal static void Reset() => _valueIndexByRow.Clear();

        internal static string GetSpokenValue(MenuButton row)
        {
            if (row == null) return "";
            string raw = UiText.Clean(GetRawValueText(row));
            int index = -1;
            bool hasIndex = row.gameObject != null && _valueIndexByRow.TryGetValue(row.gameObject.GetInstanceID(), out index);
            if (hasIndex && index >= (int)ViewerData.Volume.MUTE && index <= (int)ViewerData.Volume.FULL
                && UiText.IsVolumeMeter(raw))
                return DescribeVolume((ViewerData.Volume)index);
            if (!UiText.IsDecorative(raw)) return raw;

            // If the display has no spoken value, use the specific option that the
            // game's handler picked, not another option or the prefab meter text.
            if (hasIndex && row.valueButtons != null && row.valueButtons.TryGetValue(index, out var option)
                && option != null && option.localizedText != null)
            {
                var label = option.localizedText;
                string text = UiText.Clean(label.cachedText);
                if (text.Length == 0 && label.textField != null) text = UiText.Clean(label.textField.text);
                if (!UiText.IsDecorative(text)) return text;
            }
            return "";
        }

        private static string GetRawValueText(MenuButton row)
        {
            var value = row.valueLocalizedText;
            if (value == null) return null;
            if (!string.IsNullOrEmpty(value.cachedTextAppend)) return value.cachedTextAppend;
            if (!string.IsNullOrEmpty(value.cachedText)) return value.cachedText;
            if (!string.IsNullOrEmpty(value.overrideString)) return value.overrideString;
            return value.textField != null ? value.textField.text : null;
        }

        private static string DescribeVolume(ViewerData.Volume level)
        {
            string word;
            switch (level)
            {
                case ViewerData.Volume.MUTE: word = Loc.Get("volume_mute"); break;
                case ViewerData.Volume.REDUCED: word = Loc.Get("volume_reduced"); break;
                case ViewerData.Volume.MODERATE: word = Loc.Get("volume_moderate"); break;
                case ViewerData.Volume.ELEVATED: word = Loc.Get("volume_elevated"); break;
                case ViewerData.Volume.FULL: word = Loc.Get("volume_full"); break;
                default: return "";
            }
            return Loc.Get("volume_value", (int)level + 1, (int)ViewerData.Volume.FULL + 1, word);
        }
    }
}
