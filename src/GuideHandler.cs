using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BlippoAccess
{
    /// <summary>
    /// Announces program guide info when channel or episode data is populated.
    /// Uses Reflection to read private TextMeshProUGUI fields from ChannelGuideInfoBlock.
    /// Deduplicates announcements since PopulateInfo fires on multiple instances.
    /// </summary>
    public static class GuideHandler
    {
        private static FieldInfo _fiChannelNumber;
        private static FieldInfo _fiCallsign;
        private static FieldInfo _fiChannelName;
        private static FieldInfo _fiTitle;
        private static FieldInfo _fiSubtitle;
        private static FieldInfo _fiDetails;
        private static FieldInfo _fiGenre;
        private static FieldInfo _fiRating;
        private static FieldInfo _fiPeople;
        private static bool _fieldsResolved;

        private const float CooldownSeconds = 0.5f;

        /// <summary>
        /// Recent announcements, for duplicate suppression. The rules live in
        /// <see cref="RecentAnnouncements"/>, which is game-free so they can be tested offline.
        /// </summary>
        private static readonly RecentAnnouncements _recent =
            new RecentAnnouncements(RecentCapacity, CooldownSeconds);
        private const int RecentCapacity = 6;

        /// <summary>
        /// Suppresses the game's once-a-minute re-announcement of the unchanged programme.
        /// Keyed on episode identity rather than on elapsed time; see
        /// <see cref="EpisodeRepeatFilter"/> for why a cooldown cannot do this job.
        /// </summary>
        private static readonly EpisodeRepeatFilter _repeat = new EpisodeRepeatFilter();

        /// <summary>
        /// True while the game is inside its automatic new-time-slot refresh, which
        /// repopulates the info block without the player having asked for anything.
        /// </summary>
        /// <remarks>
        /// GameManager updates broadcast metadata. The focused FullWidthGridItem is a
        /// separate subscriber which refreshes the guide outside that callback.
        /// </remarks>
        private static int _refreshDepth;

        // Both guide panels can receive the same metadata event. Keep the compact
        // panel as a fallback without letting it replace the expanded panel's cast.
        private static GameObject _reviewSelection;
        private static EpisodeObject _reviewEpisode;
        private static ReviewSnapshot _compactReview, _expandedReview;
        private static BroadcastReviewSnapshot _broadcastReview;

        private sealed class ReviewSnapshot
        {
            public readonly ChannelGuideInfoBlock Block;
            public readonly string Text;
            public readonly string Timing;
            public readonly string ReviewText;

            public ReviewSnapshot(ChannelGuideInfoBlock block, string text, string timing = null)
            {
                Block = block;
                Text = text;
                Timing = timing;
                ReviewText = text;
                if (timing != null)
                {
                    int titleEnd = text.IndexOf('\n');
                    ReviewText = titleEnd < 0 ? text + "\n" + timing : text.Insert(titleEnd, "\n" + timing);
                }
            }

            public bool IsCurrent() => (this == _expandedReview || this == _compactReview)
                && GameManager.currentSystemScreen == SystemScreen.Type.PROGRAM_GUIDE
                && OwnsReadout(Block)
                && _reviewSelection != null && _reviewSelection == SelectedGuideRow();
        }

        private sealed class BroadcastReviewSnapshot
        {
            public readonly ChannelGuideInfoBlock Block;
            public readonly EpisodeObject Episode;
            public readonly ChannelObject Channel;
            public readonly string Text;

            public BroadcastReviewSnapshot(ChannelGuideInfoBlock block, EpisodeObject episode,
                ChannelObject channel, string text)
            {
                Block = block;
                Episode = episode;
                Channel = channel;
                Text = text;
            }

            public bool IsCurrent() => this == _broadcastReview
                && GameManager.currentSystemScreen == SystemScreen.Type.BROADCAST_DISPLAY
                && OwnsReadout(Block) && GameManager.instance.broadcastDisplay.screenEnabled
                && Channel != null && Channel == GetBroadcastReviewChannel(Block, Episode);
        }

        /// <summary>
        /// Forgets what was last announced, so the next guide announcement is never
        /// suppressed. Called when the player changes screen, because arriving somewhere is
        /// a moment where restating the current programme is information rather than noise.
        /// </summary>
        public static void Reset()
        {
            _recent.Clear();
            _repeat.Reset();
            _reviewSelection = null;
            _reviewEpisode = null;
            _compactReview = _expandedReview = null;
        }

        internal static void ResetBroadcastReview() => _broadcastReview = null;

        private static void ResolveFields()
        {
            if (_fieldsResolved) return;
            _fieldsResolved = true;

            var type = typeof(ChannelGuideInfoBlock);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;

            _fiChannelNumber = type.GetField("infoChannelNumber", flags);
            _fiCallsign = type.GetField("infoCallsign", flags);
            _fiChannelName = type.GetField("infoChannelName", flags);
            _fiTitle = type.GetField("infoTitle", flags);
            _fiSubtitle = type.GetField("infoSubtitle", flags);
            _fiDetails = type.GetField("infoDetails", flags);
            _fiGenre = type.GetField("infoGenre", flags);
            _fiRating = type.GetField("infoRating", flags);
            _fiPeople = type.GetField("infoPeople", flags);
        }

        private static string ReadField(FieldInfo fi, object instance)
        {
            if (fi == null || instance == null) return null;

            try
            {
                var tmp = fi.GetValue(instance) as TMP_Text;
                if (tmp == null) return null;
                string text = tmp.text;
                return string.IsNullOrEmpty(text) ? null : text.Trim();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Both screens populate the same component type. BroadcastDisplay updates its
        /// own metadata even while hidden. Reject it before it can affect repeat state.
        /// </summary>
        private static bool OwnsReadout(ChannelGuideInfoBlock block)
        {
            if (block == null || SignalLoss.up || CreditsHandler.IsActive) return false;
            var manager = GameManager.instance;
            if (manager == null || manager.broadcastDisplay == null) return false;
            var broadcast = manager.broadcastDisplay.metadataDisplay;
            if (broadcast == null) return false;

            // Tuning calls UpdateDisplay at the effect midpoint, which need not
            // coincide with enabling the info panel. Use its owner, not visibility.
            if (GameManager.currentSystemScreen == SystemScreen.Type.BROADCAST_DISPLAY)
                return block == broadcast;
            return GameManager.currentSystemScreen == SystemScreen.Type.PROGRAM_GUIDE
                && block != broadcast && block.isActiveAndEnabled
                && block.GetComponentInParent<ProgramGuide>() != null;
        }

        private static GameObject SelectedGuideRow()
        {
            var events = EventSystem.current;
            var selected = events == null ? null : events.currentSelectedGameObject;
            if (selected == null) return null;
            var item = selected.GetComponent<ChannelGuideSelectableItem>();
            return item != null && item.isActiveAndEnabled ? selected : null;
        }

        // The channel is set before the tune effect commits the display's episode.
        // The shared metadata block can also receive other panels' publications.
        private static ChannelObject GetBroadcastReviewChannel(ChannelGuideInfoBlock block, EpisodeObject episode)
        {
            if (block == null || episode == null || episode.show == null) return null;
            var manager = GameManager.instance;
            if (manager == null || manager.broadcastDisplay == null) return null;
            var display = manager.broadcastDisplay;
            var tuned = manager.currentlyTunedChannel;
            var channel = episode.show.channel;
            return display.metadataDisplay == block && display.episodeObject == episode
                && tuned != null && channel != null && tuned.channelNumber == channel.channelNumber
                ? tuned : null;
        }

        private static void RememberReview(ChannelGuideInfoBlock block, EpisodeObject episode, params string[] fields)
        {
            if (GameManager.currentSystemScreen != SystemScreen.Type.PROGRAM_GUIDE) return;
            var selected = SelectedGuideRow();
            if (selected == null) return;
            if (selected != _reviewSelection || episode != _reviewEpisode)
            {
                _reviewSelection = selected;
                _reviewEpisode = episode;
                _compactReview = _expandedReview = null;
            }

            string text = JoinReviewLines(fields);
            bool expanded = block.deepMetadataContainer != null;
            var previous = expanded ? _expandedReview : _compactReview;
            if (previous != null && previous.Block == block && previous.Text == text) return;
            var next = text.Length == 0 ? null : new ReviewSnapshot(block, text);
            if (expanded) _expandedReview = next;
            else _compactReview = next;
        }

        private static void RememberBroadcastReview(ChannelGuideInfoBlock block, EpisodeObject episode,
            ChannelObject channel, params string[] fields)
        {
            string text = JoinReviewLines(fields);
            var previous = _broadcastReview;
            if (previous != null && previous.Block == block && previous.Episode == episode
                && previous.Channel == channel && previous.Text == text) return;
            _broadcastReview = text.Length == 0 ? null : new BroadcastReviewSnapshot(block, episode, channel, text);
        }

        private static string JoinReviewLines(string[] fields)
        {
            var lines = new List<string>(fields.Length);
            foreach (var field in fields)
            {
                var line = UiText.Clean(field);
                if (line.Length != 0) lines.Add(line);
            }
            return string.Join("\n", lines);
        }

        private static string ReadFocusedTiming()
        {
            if (_reviewEpisode == null || _reviewSelection == null) return null;
            var row = _reviewSelection.GetComponent<GridItem>();
            if (row == null || !row.interactable || row.episodeObject != _reviewEpisode) return null;
            var bookshelf = Bookshelf.instance;
            if (bookshelf == null) return null;

            // Read the same slot position the guide uses for layout and the same
            // localized notices TuneIn uses, without invoking the action.
            var notice = row.currentPosition switch
            {
                1 => bookshelf.comingUpNextString,
                2 => bookshelf.tuneInLaterString,
                _ => null
            };
            if (notice == null) return null;
            try
            {
                string text = UiText.Clean(notice.displayString);
                return text.Length == 0 ? null : text;
            }
            catch (Exception ex)
            {
                DebugLogger.LogState("Guide timing label: " + ex.Message);
                return null;
            }
        }

        private static void PrepareGuideReview(ref ReviewSnapshot snapshot)
        {
            // The column can move at a slot boundary without repopulating the details.
            // Replace the snapshot only when the spoken notice actually changes.
            string timing = ReadFocusedTiming();
            if (timing != snapshot.Timing)
                snapshot = new ReviewSnapshot(snapshot.Block, snapshot.Text, timing);
            ScreenReader.UseReadableSnapshot(snapshot.ReviewText, snapshot.IsCurrent);
        }

        // Choose at the key press so a modal can own review while it is open and
        // the current programme can be reviewed afterwards without another announcement.
        internal static void PrepareReview()
        {
            if (_expandedReview?.IsCurrent() == true)
                PrepareGuideReview(ref _expandedReview);
            else if (_compactReview?.IsCurrent() == true)
                PrepareGuideReview(ref _compactReview);
            else if (_broadcastReview?.IsCurrent() == true)
                ScreenReader.UseReadableSnapshot(_broadcastReview.Text, _broadcastReview.IsCurrent);
        }

        /// <summary>
        /// Returns true if this text should be announced (not a duplicate within cooldown).
        /// </summary>
        private static bool ShouldAnnounce(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return _recent.ShouldAnnounce(text, Time.unscaledTime);
        }

        /// <summary>
        /// Brackets the game's automatic time-slot refresh so the guide hook can tell an
        /// unprompted repopulation from one the player caused.
        /// </summary>
        /// <remarks>
        /// <c>Config.timeSlotLength</c> is 60, so this runs once a minute for as long as the
        /// game is open. Without the bracket the guide hook cannot distinguish the tick from
        /// a player action, because both arrive as the same <c>PopulateInfo</c> call.
        /// A Finalizer rather than a Postfix clears the flag: a Postfix is skipped when the
        /// original method throws, which would leave the flag stuck on and silence the guide
        /// for the rest of the session.
        /// </remarks>
        [HarmonyPatch(typeof(GameManager), "NewTimeSlotHandler")]
        public static class TimeSlotRefreshPatch
        {
            // Target: NewTimeSlotHandler(int __timeSlot). Declared with no parameters because
            // Harmony reserves the "__" prefix on patch parameters for injected values, so
            // copying the target's own parameter name would refuse the patch at bind time.
            public static void Prefix()
            {
                HookLedger.MarkFired(typeof(TimeSlotRefreshPatch));
                _refreshDepth++;
            }

            public static void Finalizer()
            {
                _refreshDepth--;
            }
        }

        [HarmonyPatch(typeof(FullWidthGridItem), "NewTimeSlotHandler")]
        public static class GuideSlotRefreshPatch
        {
            public static void Prefix()
            {
                HookLedger.MarkFired(typeof(GuideSlotRefreshPatch));
                _refreshDepth++;
            }

            public static void Finalizer() => _refreshDepth--;
        }

        [HarmonyPatch(typeof(ChannelGuideInfoBlock), "PopulateInfo",
            new[] { typeof(ChannelObject) })]
        public static class PopulateChannelPatch
        {
            /// <summary>
            /// Announces channel info after the game populates the info block.
            /// </summary>
            public static void Postfix(ChannelGuideInfoBlock __instance)
            {
                HookLedger.MarkFired(typeof(PopulateChannelPatch));
                if (!OwnsReadout(__instance)) return;
                ResolveFields();

                string channelNum = ReadField(_fiChannelNumber, __instance);
                string callsign = ReadField(_fiCallsign, __instance);
                string title = ReadField(_fiTitle, __instance);
                string details = ReadField(_fiDetails, __instance);

                string info = "";
                if (!string.IsNullOrEmpty(channelNum))
                    info += Loc.Get("guide_channel", channelNum);
                if (!string.IsNullOrEmpty(callsign))
                    info += $", {callsign}";
                if (!string.IsNullOrEmpty(title))
                    info += $", {title}";

                RememberReview(__instance, null, info, details);
                if (!ShouldAnnounce(info)) return;

                ScreenReader.Say(info);

                if (!string.IsNullOrEmpty(details))
                    ScreenReader.SayLow(details);

                DebugLogger.Log(LogCategory.Handler, "GuideHandler", $"Channel: {info}");
            }
        }

        [HarmonyPatch(typeof(ChannelGuideInfoBlock), nameof(ChannelGuideInfoBlock.PopulateInfo),
            new[] { typeof(EpisodeObject) })]
        public static class PopulateEpisodePatch
        {
            /// <summary>
            /// Announces episode info after the game populates the info block.
            /// </summary>
            /// <remarks>
            /// Target: PopulateInfo(EpisodeObject __episodeObject). The episode arrives as
            /// <c>__0</c> rather than by name: Harmony reserves the "__" prefix for injected
            /// values, and the game's own parameter name would be parsed as an argument index
            /// and refuse the patch at bind time with no compiler warning.
            /// </remarks>
            public static void Postfix(ChannelGuideInfoBlock __instance, EpisodeObject __0)
            {
                HookLedger.MarkFired(typeof(PopulateEpisodePatch));
                bool announce = OwnsReadout(__instance);
                var reviewChannel = GetBroadcastReviewChannel(__instance, __0);
                // On Broadcast, a metadata signal for an uncommitted episode must not
                // consume the pending tune, even if it is for the same channel.
                if (GameManager.currentSystemScreen == SystemScreen.Type.BROADCAST_DISPLAY)
                    announce = announce && reviewChannel != null;
                if (!announce && reviewChannel == null) return;
                ResolveFields();

                string channelName = ReadField(_fiChannelName, __instance);
                string title = ReadField(_fiTitle, __instance);
                string subtitle = ReadField(_fiSubtitle, __instance);
                string genre = ReadField(_fiGenre, __instance);
                string rating = ReadField(_fiRating, __instance);
                string details = ReadField(_fiDetails, __instance);
                string people = ReadField(_fiPeople, __instance);

                string ratingPhrase = string.IsNullOrEmpty(rating)
                    ? null
                    : Loc.Get("guide_rated", rating);

                // Joining rules live in GuideAnnouncement so they can be tested offline. It
                // drops the subtitle when it merely repeats the title, which is what the game
                // produces for a show whose single episode carries the same name.
                string info = GuideAnnouncement.ComposeEpisode(
                    title, subtitle, channelName, genre, ratingPhrase);
                string cast = GuideAnnouncement.CollapsePeople(people);

                // The native display keeps its metadata current behind menus and
                // warnings. Retain it silently until Broadcast owns the review keys.
                if (reviewChannel != null)
                {
                    // Authored snow is programme content, not a temporary TV effect.
                    string staticNotice = __0.nonVideoEpisode && __0.snowEpisodeObject != null
                        ? Loc.Get("broadcast_static_only") : null;
                    RememberBroadcastReview(__instance, __0, reviewChannel, info, staticNotice, details, cast);
                }
                if (!announce) return;

                // Update review before applying the speech filter. Both panels redraw
                // during the slot tick, even when only one is allowed to speak.
                RememberReview(__instance, __0, info, details, cast);
                if (__0 != null && !_repeat.ShouldAnnounce(__0.GetInstanceID(), _refreshDepth > 0))
                {
                    DebugLogger.Log(LogCategory.Handler, "GuideHandler",
                        "Suppressed unprompted repeat of the current programme");
                    return;
                }
                if (!ShouldAnnounce(info)) return;

                // A channel switch produced a channel line ~0.15 s ago that is deliberately
                // still unspoken. Merging it in here means one utterance ("Channel 13, MSTV,
                // Do You Party?") instead of two that truncate each other. Returns `info`
                // unchanged when no channel is pending, which is the case when the player is
                // just moving through the guide.
                string spoken = GameManager.currentSystemScreen == SystemScreen.Type.BROADCAST_DISPLAY
                    ? BroadcastStatusHandler.Merger.OfferProgramme(info, Time.realtimeSinceStartup)
                    : info;

                ScreenReader.Say(spoken);

                if (!string.IsNullOrEmpty(details))
                    ScreenReader.SayLow(details);
                if (!string.IsNullOrEmpty(cast))
                    ScreenReader.SayLow(cast);

                DebugLogger.Log(LogCategory.Handler, "GuideHandler", $"Episode: {info}");
            }
        }
    }
}
