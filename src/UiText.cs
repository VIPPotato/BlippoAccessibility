using System.Text;

namespace BlippoAccess
{
    internal static class UiText
    {
        // Remove TMP styling but keep the native label's text, including accents.
        internal static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var builder = new StringBuilder(value.Length);
            bool insideTag = false;
            foreach (char c in value)
            {
                if (c == '<') { insideTag = true; continue; }
                if (c == '>') { insideTag = false; continue; }
                if (insideTag) continue;
                if (char.IsWhiteSpace(c))
                {
                    if (builder.Length > 0 && builder[builder.Length - 1] != ' ') builder.Append(' ');
                    continue;
                }
                builder.Append(c);
            }
            return builder.ToString().Trim();
        }

        // Native volume meters are coloured runs of the uppercase I glyph.
        // Do not mistake repeated digits (such as 11) for a meter.
        internal static bool IsVolumeMeter(string text)
        {
            int glyphs = 0;
            foreach (char c in text)
            {
                if (c == 'I') glyphs++;
                else if (c != ' ') return false;
            }
            return glyphs > 1;
        }

        internal static bool IsDecorative(string text)
        {
            if (IsVolumeMeter(text)) return true;
            foreach (char c in text)
                if (c != ' ' && c != '|' && c != '.' && c != '-' && c != '_') return false;
            return true;
        }
    }
}
