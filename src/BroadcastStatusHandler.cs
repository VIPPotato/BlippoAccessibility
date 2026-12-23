using HarmonyLib;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces channel changes on the broadcast screen so the user hears what they
    /// tuned to without needing to open the info panel. Patches the private
    /// ChangeChannelHandler in GameManager.
    /// </summary>
    public static class BroadcastStatusHandler
    {
        private const float MinIntervalSec = 0.18f;

        private static float _lastAnnouncedAt = 0f;

        [HarmonyPatch(typeof(GameManager), "ChangeChannelHandler")]
        public static class ChangeChannelPatch
        {
            /// <summary>
            /// Announces the channel (call sign + number) when it changes while on the
            /// broadcast screen. Filtered by screen so tuning that happens off-screen is silent.
            /// A short rate limit prevents duplicate fires from a single tune action; it does
            /// NOT suppress announcing the same channel on a deliberate retune.
            /// </summary>
            public static void Postfix(ChannelObject __0)
            {
                HookLedger.MarkFired(typeof(ChangeChannelPatch));
                if (GameManager.currentSystemScreen != SystemScreen.Type.BROADCAST_DISPLAY) return;
                if (__0 == null) return;

                float now = Time.realtimeSinceStartup;
                if (now - _lastAnnouncedAt < MinIntervalSec) return;
                _lastAnnouncedAt = now;

                int channelNumber = __0.channelNumber;
                string callSign = __0.callSign;
                string announcement = string.IsNullOrEmpty(callSign)
                    ? Loc.Get("broadcast_channel_number", channelNumber)
                    : Loc.Get("broadcast_channel", channelNumber, callSign);

                ScreenReader.SayHigh(announcement);
                DebugLogger.LogState($"Channel: {announcement}");
            }
        }
    }
}
