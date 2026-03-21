using System;

namespace BlippoAccess
{
    /// <summary>
    /// Provides broadcast-specific accessibility features such as elapsed time announcements.
    /// </summary>
    public static class BroadcastHandler
    {
        /// <summary>
        /// Announces the elapsed time within the current time slot as seconds and percentage.
        /// Only works when on the broadcast screen.
        /// </summary>
        public static void AnnounceElapsedTime()
        {
            if (GameManager.currentSystemScreen != SystemScreen.Type.BROADCAST_DISPLAY)
            {
                DebugLogger.Log(LogCategory.Handler, "BroadcastHandler", "Elapsed time requested but not on broadcast screen");
                return;
            }

            try
            {
                double elapsed = GameManager.currentTimeWithinSlot;
                float slotLength = Config.instance.timeSlotLength;

                int elapsedSeconds = (int)Math.Floor(elapsed);
                int totalSeconds = (int)Math.Floor(slotLength);
                int percent = (int)Math.Round(elapsed / slotLength * 100.0);

                string text = Loc.Get("broadcast_elapsed", elapsedSeconds, totalSeconds, percent);
                ScreenReader.Say(text);
                DebugLogger.Log(LogCategory.Handler, "BroadcastHandler", $"Elapsed: {elapsedSeconds}/{totalSeconds}s ({percent}%)");
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "BroadcastHandler", $"Error reading elapsed time: {ex.Message}");
            }
        }
    }
}
