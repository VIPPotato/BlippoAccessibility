using System;

namespace BlippoAccess
{
    /// <summary>
    /// Turns a tuner slider's current value into spoken guidance that says which way to go.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Game-free on purpose, like <see cref="GuideAnnouncement"/>, so the direction rules are
    /// tested with the game uninstalled.
    /// </para>
    /// <para>
    /// The problem this solves is a search, not a readout. Each of the four sliders has 20
    /// positions, <c>TunerCalibration.SetStartingOffset</c> randomises which absolute values
    /// those positions cover on every visit, and the game's only feedback is a sound per step:
    /// <c>badNoise</c> while wrong, <c>goodNoise</c> the instant a slider locks. A sighted
    /// player reads the target off the bar and walks straight to it; without sight the bare
    /// number is a value with no direction, so the only strategy left is to sweep the whole
    /// range and listen for the noise to change. Measured by
    /// <c>tools/tuner-asset-probe.py</c>.
    /// </para>
    /// <para>
    /// Saying "too low" or "too high" collapses that sweep into holding one arrow key. It is
    /// not a hint system: the target values are stated out loud in the game's own station
    /// idents ("an effective visual radiated power of 45,201 Zots"), so a sighted player is
    /// simply told them. This says less than the idents do, and only while the player is
    /// actively moving a slider they can already see the value of.
    /// </para>
    /// <para>
    /// Targets come from <c>TunerProperty.correctValue</c>, never from the ident captions: one
    /// ident states 21,322 where the tuner wants 21,332, so quoting the prose would send the
    /// player to a value the game refuses to lock. The probe reports that discrepancy.
    /// </para>
    /// </remarks>
    public static class TunerGuidance
    {
        /// <summary>
        /// Builds the spoken line for a slider's current value.
        /// </summary>
        /// <param name="value">The value the game is displaying, as its own text, e.g. "45,201".</param>
        /// <param name="target">
        /// The slider's correct value from <c>TunerProperty.correctValue</c>, or a negative
        /// number when the scene left it unset (its default is -1).
        /// </param>
        /// <param name="locked">Whether the game considers this slider correct.</param>
        /// <param name="lockedPhrase">Localized "locked".</param>
        /// <param name="lowPhrase">Localized "too low".</param>
        /// <param name="highPhrase">Localized "too high".</param>
        /// <returns>
        /// The line to speak, or null when there is nothing to say. Never throws: this runs
        /// inside a Harmony postfix on every slider movement, where an exception would
        /// silence the screen rather than report itself.
        /// </returns>
        public static string Describe(
            string value, int target, bool locked,
            string lockedPhrase, string lowPhrase, string highPhrase)
        {
            string spoken = string.IsNullOrEmpty(value) ? null : value.Trim();
            if (string.IsNullOrEmpty(spoken)) return null;

            // Locked wins over direction. The game sets `locked` by string-comparing the
            // displayed value against the target, so it is the authority on correctness even
            // where a parse of the digits would disagree.
            if (locked)
                return Join(spoken, lockedPhrase);

            // A negative target means the scene never authored one, so no direction exists.
            // Saying "too low" against a target of -1 would send the player the wrong way.
            if (target < 0) return spoken;

            if (!TryParseDisplayedValue(spoken, out int current)) return spoken;

            if (current < target) return Join(spoken, lowPhrase);
            if (current > target) return Join(spoken, highPhrase);

            // Equal digits but not locked. The game compares formatted strings, so this is
            // reachable when the display and the target format differently. Report the value
            // alone rather than claiming a direction that would be a lie in both directions.
            return spoken;
        }

        /// <summary>
        /// Reads the integer out of the value the game is displaying.
        /// </summary>
        /// <remarks>
        /// The tuner formats its values with <c>ToString("#,##")</c> and <c>ToString("#00")</c>,
        /// so a displayed value can carry group separators: "45,201". Parsing is done by
        /// keeping digits and a leading sign rather than by <c>int.Parse</c> with a culture,
        /// because the separator the game emits follows the machine's culture while the format
        /// string does not, and a mod that guesses wrong would announce the opposite
        /// direction. Anything that is not a digit or a leading '-' is dropped.
        /// </remarks>
        private static bool TryParseDisplayedValue(string text, out int value)
        {
            value = 0;
            bool negative = false;
            bool anyDigit = false;
            long accumulated = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c >= '0' && c <= '9')
                {
                    anyDigit = true;
                    accumulated = accumulated * 10 + (c - '0');

                    // Values this large are not tuner values; stop rather than overflow.
                    if (accumulated > int.MaxValue) return false;
                    continue;
                }

                if ((c == '-' || c == '\u2212') && !anyDigit && !negative)
                {
                    negative = true;
                    continue;
                }

                // Separators, spaces and unit suffixes are ignored. A letter after the digits
                // is fine ("45,201 Zots"); it carries no magnitude.
            }

            if (!anyDigit) return false;

            value = (int)(negative ? -accumulated : accumulated);
            return true;
        }

        /// <summary>
        /// Joins the value and its qualifier, dropping the qualifier when it is missing so a
        /// broken localization key leaves a bare value rather than a dangling comma.
        /// </summary>
        private static string Join(string value, string qualifier)
        {
            if (string.IsNullOrEmpty(qualifier)) return value;

            string trimmed = qualifier.Trim();
            return trimmed.Length == 0 ? value : value + ", " + trimmed;
        }
    }
}
