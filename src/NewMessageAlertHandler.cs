using HarmonyLib;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces when a new message arrives in the inbox. Patches
    /// GameManager.SendMessageToInbox, which also runs for mail already in the inbox.
    /// Suppresses announcements until the game is fully loaded so save-deserialization
    /// or boot-time seeding doesn't flood the user with alerts.
    /// </summary>
    public static class NewMessageAlertHandler
    {
        private const float MinIntervalSec = 0.5f;

        private static float _lastAnnouncedAt = 0f;

        /// <summary>
        /// Clears rate-limit state. Called on scene change.
        /// </summary>
        public static void Reset()
        {
            _lastAnnouncedAt = 0f;
        }

        [HarmonyPatch(typeof(GameManager), "SendMessageToInbox")]
        public static class SendMessagePatch
        {
            // Read the backing collection: the game's property allocates it on first use.
            public static void Prefix(string __0, out bool __state)
            {
                var viewer = ViewerData_v1.current;
                __state = Main.IsGameReady && viewer is not null && __0 != null
                    && (viewer._messagesInInbox == null || !viewer._messagesInInbox.ContainsKey(__0));
            }

            /// <summary>
            /// Announces a generic "new message" alert. The subject is available via
            /// Bookshelf.instance.messages but lives as a raw LocalizedString that hasn't
            /// been resolved to a textField yet — safer to just announce the alert and
            /// let the user open the inbox to hear the subject and body.
            /// </summary>
            public static void Postfix(string __0, bool __state)
            {
                HookLedger.MarkFired(typeof(SendMessagePatch));
                if (!__state || !Main.IsGameReady || ViewerData_v1.current?._messagesInInbox?.ContainsKey(__0) != true) return;

                float now = Time.realtimeSinceStartup;
                if (now - _lastAnnouncedAt < MinIntervalSec) return;
                _lastAnnouncedAt = now;

                ScreenReader.SayHigh(Loc.Get("new_message_alert"));
                DebugLogger.LogState("New message alert");
            }
        }
    }
}
