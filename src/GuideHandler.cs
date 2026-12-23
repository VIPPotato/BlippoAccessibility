using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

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

        private static string _lastAnnounced = "";
        private static float _lastAnnouncedTime;
        private const float CooldownSeconds = 0.5f;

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
        /// Returns true if the current screen is one where guide info should be announced.
        /// </summary>
        private static bool IsOnRelevantScreen()
        {
            var screen = GameManager.currentSystemScreen;
            return screen == SystemScreen.Type.PROGRAM_GUIDE
                || screen == SystemScreen.Type.BROADCAST_DISPLAY;
        }

        /// <summary>
        /// Returns true if this text should be announced (not a duplicate within cooldown).
        /// </summary>
        private static bool ShouldAnnounce(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (!IsOnRelevantScreen()) return false;

            float now = Time.unscaledTime;
            if (text == _lastAnnounced && (now - _lastAnnouncedTime) < CooldownSeconds)
                return false;

            _lastAnnounced = text;
            _lastAnnouncedTime = now;
            return true;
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
            public static void Postfix(ChannelGuideInfoBlock __instance)
            {
                HookLedger.MarkFired(typeof(PopulateEpisodePatch));
                ResolveFields();

                string channelName = ReadField(_fiChannelName, __instance);
                string title = ReadField(_fiTitle, __instance);
                string subtitle = ReadField(_fiSubtitle, __instance);
                string genre = ReadField(_fiGenre, __instance);
                string rating = ReadField(_fiRating, __instance);
                string details = ReadField(_fiDetails, __instance);
                string people = ReadField(_fiPeople, __instance);

                string info = "";
                if (!string.IsNullOrEmpty(title))
                    info += title;
                if (!string.IsNullOrEmpty(subtitle))
                    info += $", {subtitle}";
                if (!string.IsNullOrEmpty(channelName))
                    info += $", {channelName}";
                if (!string.IsNullOrEmpty(genre))
                    info += $", {genre}";
                if (!string.IsNullOrEmpty(rating))
                    info += $", {Loc.Get("guide_rated", rating)}";

                if (!ShouldAnnounce(info)) return;

                ScreenReader.Say(info);

                if (!string.IsNullOrEmpty(details))
                    ScreenReader.SayLow(details);
                if (!string.IsNullOrEmpty(people))
                    ScreenReader.SayLow(people);

                DebugLogger.Log(LogCategory.Handler, "GuideHandler", $"Episode: {info}");
            }
        }
    }
}
