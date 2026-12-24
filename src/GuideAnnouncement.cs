using System;
using System.Collections.Generic;

namespace BlippoAccess
{
    /// <summary>
    /// Builds the single spoken line for a program-guide entry out of the info block's
    /// separate text fields.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Game-free on purpose, like <see cref="RecentAnnouncements"/>: the joining rules are
    /// what produced a reported defect, so they are tested with the game uninstalled.
    /// </para>
    /// <para>
    /// The title and subtitle come from two different assets. In
    /// <c>ChannelGuideInfoBlock.PopulateInfo(EpisodeObject)</c> the game assigns
    /// <c>infoTitle.text = episode.show.title</c> and <c>infoSubtitle.text = episode.title</c>.
    /// For a channel whose show has exactly one episode of the same name — the Blippo+ full
    /// credits channel is the case in the 15:05 session log — both resolve to the same string
    /// and the mod spoke "Blippo+ Full Credits, Blippo+ Full Credits, Blippo+, Credits,
    /// Rated NFO". That repeat lives inside one utterance, so no duplicate-suppression window
    /// can catch it; it has to be removed while the line is being built.
    /// </para>
    /// <para>
    /// The five fields are independent assets and the game does not coordinate them, so the
    /// same words can arrive in any PAIR of them, not only title and subtitle. A census of the
    /// three session logs found the subtitle/genre pair 20 times ("Small Talk, Credits,
    /// Blippian Public System, Credits, Rated NFO", where the episode is named Credits and the
    /// genre is also Credits) against 5 of the title/subtitle pair the original rule caught,
    /// plus one title/channel pair ("Femtofax, Femtofax", a show named after its own channel).
    /// Comparing only against the title therefore left the defect's most common shape in place.
    /// Each field is now checked against the fields already in the line, which also covers the
    /// pairs no session has hit yet.
    /// </para>
    /// </remarks>
    public static class GuideAnnouncement
    {
        /// <summary>
        /// Joins the episode fields into one spoken line, dropping any that are empty and any
        /// that merely repeat a field already in the line.
        /// </summary>
        /// <param name="ratingPhrase">
        /// The rating already phrased for speech, e.g. "Rated NFO", or null when the game
        /// left the rating blank. Localization happens in the caller so this stays game-free.
        /// </param>
        /// <remarks>
        /// Field order is the announcement's information order — what the show is, then which
        /// episode, then where it is, then what kind it is, then its rating — so when two fields
        /// carry the same words the EARLIER one survives and the later one is dropped.
        /// </remarks>
        public static string ComposeEpisode(
            string title, string subtitle, string channelName, string genre, string ratingPhrase)
        {
            var parts = new List<string>(5);

            AddIfNewAndPresent(parts, title);
            AddIfNewAndPresent(parts, subtitle);
            AddIfNewAndPresent(parts, channelName);
            AddIfNewAndPresent(parts, genre);
            AddIfNewAndPresent(parts, ratingPhrase);

            return string.Join(", ", parts.ToArray());
        }

        /// <summary>
        /// Collapses a comma-separated list, such as the info block's cast list, so a name the
        /// game supplies more than once is spoken once.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The cast list arrives as one preformatted string and is spoken unfiltered, so a
        /// repeat inside it survives every other guard the mod has: it is a single utterance,
        /// which no duplicate-suppression window can split, and it never passes through
        /// <see cref="ComposeEpisode"/>. Clone Trois listed "Seemie Simmons" three times in the
        /// 1.3.2 session log and the mod read all three.
        /// </para>
        /// <para>
        /// A list with nothing to collapse is returned unchanged rather than reassembled, so
        /// whatever spacing the asset author chose survives for every list the game got right.
        /// </para>
        /// </remarks>
        public static string CollapsePeople(string people)
        {
            if (string.IsNullOrEmpty(people)) return people;
            if (people.IndexOf(',') < 0) return people;

            var parts = new List<string>();
            foreach (string field in people.Split(','))
            {
                AddIfNewAndPresent(parts, field);
            }

            // Nothing was dropped, so the game's own string is already correct.
            if (parts.Count == CountNonEmptyFields(people)) return people;

            return string.Join(", ", parts.ToArray());
        }

        /// <summary>
        /// Counts the fields a comma-separated string contributes, ignoring blank ones.
        /// </summary>
        private static int CountNonEmptyFields(string value)
        {
            int count = 0;
            foreach (string field in value.Split(','))
            {
                if (!string.IsNullOrEmpty(field) && field.Trim().Length > 0) count++;
            }
            return count;
        }

        /// <summary>
        /// Appends a field when it carries text the line does not already say, so an absent
        /// field leaves no stray separator and repeated words are not read twice.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The previous implementation appended ", " ahead of every field after the title,
        /// which produced a leading comma whenever the title itself was empty. Building a list
        /// and joining once removes that class of defect rather than guarding each field.
        /// </para>
        /// <para>
        /// Compared case-insensitively after trimming. Two fields differing only by case or
        /// padding are still the same words to a listener, and fields differing only in
        /// capitalisation would be read aloud identically anyway, so speaking both would be the
        /// same stutter. Only an EXACT repeat is dropped: a field that merely extends an earlier
        /// one, as an episode-numbered subtitle does ("Small Talk" then "Small Talk 2"), is
        /// still distinct information and is kept.
        /// </para>
        /// </remarks>
        private static void AddIfNewAndPresent(List<string> parts, string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            string trimmed = value.Trim();
            if (trimmed.Length == 0) return;

            foreach (string existing in parts)
            {
                if (string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase)) return;
            }

            parts.Add(trimmed);
        }
    }
}
