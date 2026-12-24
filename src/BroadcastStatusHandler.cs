using HarmonyLib;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces channel changes on the broadcast screen so the user hears what they
    /// tuned to without needing to open the info panel. Patches the private
    /// ChangeChannelHandler in GameManager.
    /// </summary>
    /// <remarks>
    /// The channel line is not spoken here. It is handed to <see cref="ChannelAnnouncementMerger"/>,
    /// which holds it briefly so the programme line arriving ~0.15 s later from
    /// <c>ChannelGuideInfoBlock.PopulateInfo</c> can be spoken as one utterance. Speaking it
    /// immediately is what caused the channel name to be truncated mid-word. A channel that
    /// never gets a programme line is still announced, by <see cref="Update"/> below.
    /// </remarks>
    public static class BroadcastStatusHandler
    {
        private const float MinIntervalSec = 0.18f;

        private static ChannelObject _lastChannel;
        private static float _lastAnnouncedAt;

        private static readonly ChannelAnnouncementMerger _merger = new ChannelAnnouncementMerger();

        /// <summary>
        /// The merge buffer, shared with the guide hook that supplies the programme line.
        /// </summary>
        public static ChannelAnnouncementMerger Merger => _merger;

        /// <summary>
        /// Speaks a held channel line once its merge window has passed, so tuning to a channel
        /// with no programme data still announces instead of going silent. Called each frame
        /// from Main.OnUpdate.
        /// </summary>
        public static void Update()
        {
            if (!_merger.HasPendingChannel) return;
            var manager = GameManager.instance;
            if (GameManager.currentSystemScreen != SystemScreen.Type.BROADCAST_DISPLAY
                || SignalLoss.up || CreditsHandler.IsActive || manager == null
                || manager.currentlyTunedChannel != _lastChannel)
            {
                Reset();
                return;
            }
            string pending = _merger.TakeExpiredChannel(Time.realtimeSinceStartup);
            if (string.IsNullOrEmpty(pending)) return;

            ScreenReader.SayHigh(pending);
            DebugLogger.LogState($"Channel (no programme followed): {pending}");
        }

        /// <summary>
        /// Drops a held channel line when leaving the broadcast screen, so it cannot surface
        /// later on a screen where it has no context.
        /// </summary>
        public static void Reset()
        {
            _lastChannel = null;
            _merger.Reset();
        }

        [HarmonyPatch(typeof(GameManager), "ChangeChannelHandler")]
        public static class ChangeChannelPatch
        {
            /// <summary>
            /// Captures the channel (call sign + number) when it changes while on the
            /// broadcast screen. Filtered by screen so tuning that happens off-screen is silent.
            /// A short rate limit prevents duplicate fires from a single tune action; it does
            /// NOT suppress announcing the same channel on a deliberate retune.
            /// </summary>
            public static void Postfix(ChannelObject __0)
            {
                HookLedger.MarkFired(typeof(ChangeChannelPatch));
                var manager = GameManager.instance;
                if (GameManager.currentSystemScreen != SystemScreen.Type.BROADCAST_DISPLAY
                    || SignalLoss.up || CreditsHandler.IsActive || __0 == null || manager == null
                    || __0 != manager.currentlyTunedChannel) return;

                float now = Time.realtimeSinceStartup;
                if (__0 == _lastChannel && now - _lastAnnouncedAt < MinIntervalSec) return;
                _lastChannel = __0;
                _lastAnnouncedAt = now;

                int channelNumber = __0.channelNumber;
                string callSign = __0.callSign;
                string announcement = string.IsNullOrEmpty(callSign)
                    ? Loc.Get("broadcast_channel_number", channelNumber)
                    : Loc.Get("broadcast_channel", channelNumber, callSign);

                _merger.OfferChannel(announcement, now);
                DebugLogger.LogState($"Channel held for merge: {announcement}");
            }
        }
    }
}
