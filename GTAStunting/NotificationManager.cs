using System.Collections.Generic;
using GTA;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Manages custom on-screen notifications with stacking support.
    /// </summary>
    public static class NotificationManager
    {
        #region Types

        private class NotificationEntry
        {
            public string Message;
            public float ExpireTime; // Game time when this notification expires
        }

        #endregion

        #region Configuration

        /// <summary>
        /// Duration in seconds before notifications fade out.
        /// </summary>
        public const float NOTIFICATION_DURATION = 7f;

        /// <summary>
        /// X position (0-1, right-aligned so this is the right edge).
        /// </summary>
        private const float POSITION_X = 0.99f;

        /// <summary>
        /// Starting Y position (top of screen).
        /// </summary>
        private const float POSITION_Y = 0.02f;

        /// <summary>
        /// Vertical spacing between stacked notifications.
        /// </summary>
        private const float LINE_SPACING = 0.04f;

        /// <summary>
        /// Text scale for notifications.
        /// </summary>
        private const float TEXT_SCALE = 0.8f;

        #endregion

        #region State

        private static List<NotificationEntry> activeNotifications = new List<NotificationEntry>();
        private static bool isEnabled = true;

        #endregion

        #region Public Methods

        /// <summary>
        /// Enables or disables the notification system.
        /// </summary>
        public static void SetEnabled(bool enabled)
        {
            isEnabled = enabled;
            if (!enabled)
            {
                activeNotifications.Clear();
            }
        }

        /// <summary>
        /// Shows a notification message that will stack below existing notifications.
        /// </summary>
        public static void Show(string message)
        {
            if (!isEnabled) return;

            float currentTime = (float)Game.GameTime / 1000f;
            float expireTime = currentTime + NOTIFICATION_DURATION;

            activeNotifications.Add(new NotificationEntry
            {
                Message = message,
                ExpireTime = expireTime
            });
        }

        /// <summary>
        /// Updates notification state and draws all active notifications.
        /// Call this every frame from OnTick.
        /// </summary>
        public static void DrawNotifications()
        {
            if (!isEnabled || activeNotifications.Count == 0) return;

            float currentTime = (float)Game.GameTime / 1000f;

            // Remove expired notifications (from front of list)
            while (activeNotifications.Count > 0 && activeNotifications[0].ExpireTime <= currentTime)
            {
                activeNotifications.RemoveAt(0);
            }

            // Draw remaining notifications
            float y = POSITION_Y;
            foreach (var notification in activeNotifications)
            {
                DrawNotificationText(notification.Message, POSITION_X, y);
                y += LINE_SPACING;
            }
        }

        /// <summary>
        /// Clears all active notifications immediately.
        /// </summary>
        public static void ClearAll()
        {
            activeNotifications.Clear();
        }

        #endregion

        #region Private Methods

        private static void DrawNotificationText(string text, float x, float y)
        {
            // Set up text properties
            Function.Call(Hash.SET_TEXT_FONT, 4); // Font 4 = Pricedown-like, clean
            Function.Call(Hash.SET_TEXT_SCALE, TEXT_SCALE, TEXT_SCALE);
            Function.Call(Hash.SET_TEXT_COLOUR, 255, 255, 0, 255); // Yellow
            Function.Call(Hash.SET_TEXT_RIGHT_JUSTIFY, true);
            Function.Call(Hash.SET_TEXT_WRAP, 0f, x); // Right-justify to x position
            Function.Call(Hash.SET_TEXT_OUTLINE); // Black outline for readability

            // Begin text display
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
        }

        #endregion
    }
}
