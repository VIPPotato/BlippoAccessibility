namespace BlippoAccess
{
    /// <summary>
    /// Builds the spoken lines for the credits roll. Game-free on purpose, so the rules can
    /// be tested with the game closed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The roll is not uniform. <c>Credits.sections</c> holds 53 entries and only 48 of them
    /// are <c>CreditsSection</c>s; entries 0 to 4 are title cards, authored as a single
    /// TextMeshPro label on the section root, or for entry 4 as an <c>Image</c> with no text at
    /// all. Read out of <c>level1</c> by <c>tools/credits-asset-probe.py</c> rather than
    /// inferred from behaviour: that is why a handler which only knows how to read a heading
    /// plus <c>Credit</c> rows logged "Section 0:  (0 entries)" five times and said nothing.
    /// </para>
    /// <para>
    /// A line break means different things in the two shapes, which is why one shared cleaner
    /// cannot serve both. On a card the break is typography: "a / TELEFANTASY STUDIOS /
    /// production" is one phrase set over four lines, so the breaks become spaces. In a credit
    /// row the break is a list separator: one role can name six people on six lines, and
    /// flattening those to spaces produced "Produced by, Jona Bechtolt Claire L. Evans JJ
    /// Stratford", which reads as one impossibly long name.
    /// </para>
    /// </remarks>
    public static class CreditsSpeech
    {
        /// <summary>
        /// The spoken line for a title card, or null when the card has nothing to say.
        /// </summary>
        /// <param name="text">The card's rendered label, if it has one.</param>
        /// <param name="logoName">The card GameObject's name, used when the card is image-only.</param>
        /// <param name="logoTemplate">Localized format for an image-only card, such as "{0} logo".</param>
        /// <remarks>
        /// An image-only card is announced from its object name rather than skipped. Entry 4 is
        /// the game's own wordmark, and silence there would read as the mod having died partway
        /// through the roll.
        /// </remarks>
        public static string Card(string text, string logoName, string logoTemplate)
        {
            string spoken = UiText.Clean(text);
            if (spoken.Length > 0) return spoken;

            string name = UiText.Clean(logoName);
            if (name.Length == 0) return null;

            return string.IsNullOrEmpty(logoTemplate) ? name : string.Format(logoTemplate, name);
        }

        /// <summary>
        /// The spoken heading for a real section, or null when it has none to announce.
        /// </summary>
        /// <param name="label">Text of the section's rendered title field.</param>
        /// <param name="labelShown">
        /// Whether that field is actually visible. Four of the late sections keep a leftover
        /// "Do You Party?" heading inside an inactive object; announcing it would name the
        /// wrong show over sections that have nothing to do with it.
        /// </param>
        /// <param name="renderedSource">
        /// The title the game's own <c>SetHeader</c> would fill the field with, used when a
        /// visible field is still blank.
        /// </param>
        public static string Heading(string label, bool labelShown, string renderedSource)
        {
            if (labelShown)
            {
                string rendered = UiText.Clean(label);
                if (rendered.Length > 0) return rendered;
            }

            string fromSource = UiText.Clean(renderedSource);
            return fromSource.Length > 0 ? fromSource : null;
        }

        /// <summary>
        /// The spoken line for one credit row, or null when the row carries no text.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Both fields are lists first and strings second. Markup is stripped before the split
        /// because the game wraps casing tags around the whole list, so an
        /// <c>&lt;uppercase&gt;</c> opened on one line closes on a later one. Splitting first
        /// would leave tag fragments attached to names, and a tag inside a surname
        /// ("Stephen M&lt;lowercase&gt;c&lt;/lowercase&gt;Gregor") would split it in two.
        /// </para>
        /// <para>
        /// A line opening with "(" continues the line above it rather than starting an item:
        /// the cast rows credit an actor and put the character's alias on the next line, and
        /// "(as Kiki Carbon)" alone is not a person.
        /// </para>
        /// </remarks>
        public static string Row(string role, string name, string entryTemplate)
        {
            string spokenRole = JoinLines(role);
            string spokenName = JoinLines(name);

            if (spokenRole.Length > 0 && spokenName.Length > 0)
                return string.IsNullOrEmpty(entryTemplate)
                    ? spokenRole + ", " + spokenName
                    : string.Format(entryTemplate, spokenRole, spokenName);

            if (spokenName.Length > 0) return spokenName;
            if (spokenRole.Length > 0) return spokenRole;
            return null;
        }

        /// <summary>
        /// Turns a multi-line field into one comma-separated list, keeping a bracketed
        /// continuation attached to the line it describes.
        /// </summary>
        private static string JoinLines(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;

            // Strip markup first: a casing tag can span a line break.
            string stripped = UiText.StripMarkup(value);

            var builder = new System.Text.StringBuilder(stripped.Length);
            foreach (string line in stripped.Split('\n'))
            {
                string item = UiText.Clean(line);
                if (item.Length == 0) continue;

                if (builder.Length == 0)
                {
                    builder.Append(item);
                }
                else if (item[0] == '(')
                {
                    // A note about the previous line, not an item of its own.
                    builder.Append(' ').Append(item);
                }
                else
                {
                    builder.Append(", ").Append(item);
                }
            }

            return builder.ToString();
        }
    }
}
