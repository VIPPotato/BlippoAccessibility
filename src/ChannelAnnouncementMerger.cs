using System;
using System.Collections.Generic;

namespace BlippoAccess
{
    /// <summary>
    /// Merges the channel line and the programme line into one utterance, so tuning to a
    /// channel says "Channel 13, MSTV, Do You Party?" instead of cutting itself off.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Game-free on purpose, so the merge window and the joining rules are tested with the game
    /// uninstalled.
    /// </para>
    /// <para>
    /// The defect: a channel switch produces two separate facts about 0.15 s apart. First
    /// <c>GameManager.ChangeChannelHandler</c> gives the channel, then the game repopulates the
    /// info block and <c>ChannelGuideInfoBlock.PopulateInfo</c> gives the programme. Both speak
    /// with interrupt, so the second truncates the first and the channel name is usually lost
    /// mid-word. Both are wanted; only the collision is not.
    /// </para>
    /// <para>
    /// This holds the channel line briefly instead of speaking it. If the programme line arrives
    /// inside the window, the two are spoken as one line. If it does not, the channel line is
    /// spoken alone when the window expires. A channel with no programme data therefore still
    /// announces, which matters because silence after a key press is indistinguishable from a
    /// dead mod.
    /// </para>
    /// <para>
    /// Time is passed in rather than read from <c>UnityEngine.Time</c>, which keeps this class
    /// game-free and lets the tests drive the window directly instead of sleeping.
    /// </para>
    /// </remarks>
    public sealed class ChannelAnnouncementMerger
    {
        /// <summary>
        /// How long a channel line waits for its programme line.
        /// </summary>
        /// <remarks>
        /// The logged gap between the two hooks is about 0.15 s. 0.4 s leaves room for a slower
        /// frame without making a programme-less channel feel unacknowledged. Long enough to
        /// catch the pair, short enough that the delay reads as speech latency rather than as a
        /// dropped key press.
        /// </remarks>
        public const float DefaultWindowSeconds = 0.4f;

        private readonly float _windowSeconds;

        private string _pendingChannel;
        private float _pendingSince;
        private bool _hasPending;

        public ChannelAnnouncementMerger() : this(DefaultWindowSeconds) { }

        public ChannelAnnouncementMerger(float windowSeconds)
        {
            _windowSeconds = windowSeconds;
        }

        /// <summary>
        /// True while a channel line is waiting for its programme line.
        /// </summary>
        public bool HasPendingChannel => _hasPending;

        /// <summary>
        /// Offers the channel line. Returns what to speak now, which is normally nothing:
        /// the line is held so the programme line can join it.
        /// </summary>
        /// <remarks>
        /// A second channel line arriving while one is still pending means the player tuned
        /// again before the programme resolved. The older line is then stale and is dropped
        /// rather than spoken, because announcing a channel the player has already left is
        /// worse than saying nothing about it.
        /// </remarks>
        public string OfferChannel(string channelLine, float now)
        {
            if (string.IsNullOrEmpty(channelLine)) return null;

            _pendingChannel = channelLine.Trim();
            _pendingSince = now;
            _hasPending = _pendingChannel.Length > 0;

            return null;
        }

        /// <summary>
        /// Offers the programme line. Returns the merged line when a channel line is still
        /// pending, otherwise the programme line unchanged.
        /// </summary>
        public string OfferProgramme(string programmeLine, float now)
        {
            string programme = string.IsNullOrEmpty(programmeLine) ? null : programmeLine.Trim();

            if (!_hasPending)
                return string.IsNullOrEmpty(programme) ? null : programme;

            // Expired: the pending channel is no longer part of this action. Speak it through
            // TakeExpiredChannel instead; merging across the gap would attach a channel name to
            // a programme change the player caused separately, minutes later.
            if (now - _pendingSince > _windowSeconds)
                return string.IsNullOrEmpty(programme) ? null : programme;

            string channel = _pendingChannel;
            Clear();

            if (string.IsNullOrEmpty(programme)) return channel;

            // The programme line already carries the channel NAME (ChannelGuideInfoBlock's
            // infoChannelName), while the channel line carries the number and call sign. Only
            // drop a part that repeats outright; a call sign and a channel name differ.
            if (RepeatsAll(channel, programme)) return programme;

            return channel + ", " + programme;
        }

        /// <summary>
        /// Returns the pending channel line once its window has passed, so a channel with no
        /// programme data is still announced. Returns null while the window is open or when
        /// nothing is pending.
        /// </summary>
        /// <remarks>
        /// Called from the mod's per-frame update. Polling rather than a timer: a coroutine
        /// would need a MonoBehaviour and would keep running across a screen change.
        /// </remarks>
        public string TakeExpiredChannel(float now)
        {
            if (!_hasPending) return null;
            if (now - _pendingSince <= _windowSeconds) return null;

            string channel = _pendingChannel;
            Clear();
            return channel;
        }

        /// <summary>
        /// Drops any pending channel line without speaking it.
        /// </summary>
        /// <remarks>
        /// Called on a screen change. A channel line held while the player leaves the broadcast
        /// screen would otherwise surface on the next screen, where it is out of context.
        /// </remarks>
        public void Reset()
        {
            Clear();
        }

        private void Clear()
        {
            _pendingChannel = null;
            _pendingSince = 0f;
            _hasPending = false;
        }

        /// <summary>
        /// True when every comma-separated part of the channel line already appears in the
        /// programme line, making the channel line pure repetition.
        /// </summary>
        private static bool RepeatsAll(string channel, string programme)
        {
            string[] parts = channel.Split(',');
            var wanted = new List<string>(parts.Length);

            foreach (string part in parts)
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0) wanted.Add(trimmed);
            }

            if (wanted.Count == 0) return true;

            foreach (string part in wanted)
            {
                if (programme.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }

            return true;
        }
    }
}
