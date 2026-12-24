namespace BlippoAccess
{
    /// <summary>
    /// Suppresses a guide announcement that repeats the programme already announced, when the
    /// repeat was not asked for by the player.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Game-free on purpose so the rule can be tested with the game uninstalled. The caller
    /// supplies the episode's identity and whether the player prompted this repopulation.
    /// </para>
    /// <para>
    /// This exists because the game re-announces the current programme once a minute.
    /// <c>Config.timeSlotLength</c> is 60, and <c>GameManager.NewTimeSlotHandler</c> calls
    /// <c>broadcastDisplay.UpdateDisplay(...)</c> on every new time slot. The
    /// <c>BroadcastDisplay.episodeObject</c> setter then calls
    /// <c>metadataDisplay.PopulateInfo(...)</c> unconditionally, so the mod's guide hook fires
    /// again with identical text whether or not the programme actually changed. The 15:05
    /// session log shows it at exactly 60-second spacing while parked on channel 25:
    /// 15:07:02.459, 15:08:02.432, 15:09:02.432.
    /// </para>
    /// <para>
    /// Time-based cooldowns cannot solve this. <see cref="RecentAnnouncements"/> works in
    /// half-seconds and <see cref="ScreenReader"/> in milliseconds, and stretching either to
    /// span a minute would start swallowing the fast navigation they exist to protect. The
    /// question is not "was this said recently" but "is this the same programme", so this
    /// filter compares identity and holds no clock at all.
    /// </para>
    /// <para>
    /// Identity, not text. Two different episodes can share a spoken line — a rerun in a later
    /// slot, or two channels airing an identically titled short — and those are genuine
    /// changes the player must hear. Conversely the same episode can produce slightly
    /// different text as optional fields populate.
    /// </para>
    /// </remarks>
    public sealed class EpisodeRepeatFilter
    {
        private bool _haveLast;
        private int _lastEpisodeId;

        /// <summary>
        /// Returns true when this episode is new information and should be announced, and
        /// records it as the most recent announcement.
        /// </summary>
        /// <param name="episodeId">
        /// Stable identity for the episode asset within this session.
        /// </param>
        /// <param name="unprompted">
        /// True when the game repopulated the info block on its own, as the once-a-minute time
        /// slot tick does. False when the player caused it, such as moving through the guide.
        /// A prompted repeat is always announced: pressing a key and hearing nothing is
        /// indistinguishable from the mod having died, so a repeat is the correct answer even
        /// when the content did not change.
        /// </param>
        public bool ShouldAnnounce(int episodeId, bool unprompted)
        {
            if (unprompted && _haveLast && episodeId == _lastEpisodeId) return false;

            _haveLast = true;
            _lastEpisodeId = episodeId;
            return true;
        }

        /// <summary>
        /// Forgets the last announced episode, so the next announcement is never suppressed.
        /// </summary>
        /// <remarks>
        /// This is what re-arms the filter, and it is the reason the filter needs no expiry
        /// timer. An unchanged programme stays silent for as long as the player sits with it,
        /// which is the whole point during a credits roll, while every event that makes the
        /// programme worth restating again — arriving on a screen, changing channel — calls
        /// this. The player can also ask at any time with the repeat-last key.
        /// </remarks>
        public void Reset()
        {
            _haveLast = false;
        }
    }
}
