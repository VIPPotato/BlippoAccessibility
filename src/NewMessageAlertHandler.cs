using HarmonyLib;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Announces when a new message arrives in the inbox. Patches
    /// GameManager.SendMessageToInbox (called once per genuinely-new message).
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
            /// <summary>
            /// Announces a generic "new message" alert. The subject is available via
            /// Bookshelf.instance.messages but lives as a raw LocalizedString that hasn't
            /// been resolved to a textField yet — safer to just announce the alert and
            /// let the user open the inbox to hear the subject and body.
            /// </summary>
            public static void Postfix()
            {
                HookLedger.MarkFired(typeof(SendMessagePatch));
                if (!Main.IsGameReady) return;

                float now = Time.realtimeSinceStartup;
                if (now - _lastAnnouncedAt < MinIntervalSec) return;
                _lastAnnouncedAt = now;

                ScreenReader.SayHigh(Loc.Get("new_message_alert"));
                DebugLogger.LogState("New message alert");
            }
        }
    }
}
