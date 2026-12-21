using System;
using System.Collections.Generic;

namespace BlippoAccess
{
    /// <summary>
    /// Suppresses duplicate announcements within a short cooldown, including variants of one
    /// announcement that differ only by trailing fields.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This class is deliberately free of Unity and game types: the caller supplies the current
    /// time. That keeps the duplicate-suppression rules testable with the game uninstalled,
    /// which matters because the rule is subtle and was wrong in the shipped v1.2.0 build.
    /// </para>
    /// <para>
    /// A single "last announced" string is not enough. The game repopulates several info blocks
    /// for one selection and their field sets differ, so the same episode produced
    /// "Lens on Life, Credits, Blippian Public System, Credits, Rated NFO" and the shorter
    /// "Lens on Life, Credits, Blippian Public System" alternately. Each new variant overwrote
    /// the other as "last", so neither was ever recognised as a repeat and the 13:32 session
    /// announced one episode three times inside 40 milliseconds. Remembering the recent few
    /// instead of only the latest suppresses the whole burst.
    /// </para>
    /// <para>
    /// Prefix variants count as the same announcement because the shorter text is what the
    /// longer one starts with; hearing both back to back is the stutter. Two genuinely
    /// different announcements inside the cooldown are both allowed through, because fast
    /// navigation is not a duplicate burst.
    /// </para>
    /// </remarks>
    public sealed class RecentAnnouncements
    {
        private readonly List<string> _texts;
        private readonly List<float> _times;
        private readonly int _capacity;
        private readonly float _cooldownSeconds;

        /// <param name="capacity">
        /// How many recent announcements to remember. One selection can repopulate several info
        /// blocks, so this must exceed the largest expected burst.
        /// </param>
        /// <param name="cooldownSeconds">
        /// How long a remembered announcement suppresses its repeats and variants.
        /// </param>
        public RecentAnnouncements(int capacity = 6, float cooldownSeconds = 0.5f)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException("capacity");
            if (cooldownSeconds < 0f) throw new ArgumentOutOfRangeException("cooldownSeconds");

            _capacity = capacity;
            _cooldownSeconds = cooldownSeconds;
            _texts = new List<string>(capacity);
            _times = new List<float>(capacity);
        }

        /// <summary>
        /// Returns true if <paramref name="text"/> should be announced, and records it.
        /// Returns false for empty text and for repeats or prefix variants inside the cooldown.
        /// </summary>
        /// <param name="now">Current time in seconds; must not go backwards.</param>
        public bool ShouldAnnounce(string text, float now)
        {
            if (string.IsNullOrEmpty(text)) return false;

            for (int i = _texts.Count - 1; i >= 0; i--)
            {
                if ((now - _times[i]) >= _cooldownSeconds)
                {
                    // Entries are appended in time order, so this one and everything below it
                    // have expired and can never suppress anything again.
                    _texts.RemoveRange(0, i + 1);
                    _times.RemoveRange(0, i + 1);
                    break;
                }

                if (IsSameAnnouncement(_texts[i], text)) return false;
            }

            if (_texts.Count == _capacity)
            {
                _texts.RemoveAt(0);
                _times.RemoveAt(0);
            }
            _texts.Add(text);
            _times.Add(now);
            return true;
        }

        /// <summary>
        /// Treats identical texts, and texts where one is a prefix of the other, as the same
        /// announcement.
        /// </summary>
        private static bool IsSameAnnouncement(string seen, string text)
        {
            if (seen == text) return true;

            string shorter = seen.Length < text.Length ? seen : text;
            string longer = seen.Length < text.Length ? text : seen;

            // A field boundary keeps "Small Talk" from suppressing "Small Talker": a real prefix
            // variant continues with the ", " that joins spoken fields.
            return longer.StartsWith(shorter, StringComparison.Ordinal)
                && longer.Length > shorter.Length
                && longer[shorter.Length] == ',';
        }

        /// <summary>
        /// Forgets all remembered announcements, so the next call is never suppressed.
        /// Used when the screen changes and a repeat is genuinely new information.
        /// </summary>
        public void Clear()
        {
            _texts.Clear();
            _times.Clear();
        }
    }
}
