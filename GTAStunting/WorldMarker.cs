using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Renders an X-shaped marker in world space that is always visible through terrain/buildings.
    /// The marker maintains a constant screen size regardless of distance.
    /// </summary>
    public static class WorldMarker
    {
        private static Vector3 markerPosition;
        private static bool isSet = false;
        
        // Marker appearance
        private static readonly Color MarkerColor = Color.FromArgb(255, 255, 100, 100); // Red-ish
        private const float SCREEN_SIZE = 0.0075f; // Size in screen coordinates (half of original)
        
        /// <summary>
        /// Sets the marker at the player's current position.
        /// </summary>
        public static void SetAtPlayer()
        {
            Ped ped = Game.Player.Character;
            if (ped == null || !ped.Exists()) return;
            
            // Use vehicle position if in vehicle, otherwise ped position
            if (ped.IsInVehicle() && ped.CurrentVehicle != null)
            {
                markerPosition = ped.CurrentVehicle.Position;
            }
            else
            {
                markerPosition = ped.Position;
            }
            
            isSet = true;
            GTAS.Notify($"Marker Set ({markerPosition.X:F0}, {markerPosition.Y:F0}, {markerPosition.Z:F0})");
        }
        
        /// <summary>
        /// Clears the marker.
        /// </summary>
        public static void Clear()
        {
            isSet = false;
            GTAS.Notify("Marker Cleared");
        }
        
        /// <summary>
        /// Toggles the marker on/off. If off, sets at current position. If on, clears it.
        /// </summary>
        public static void Toggle()
        {
            if (isSet)
                Clear();
            else
                SetAtPlayer();
        }
        
        /// <summary>
        /// Draws the marker. Should be called every frame from OnTick.
        /// </summary>
        public static void Draw()
        {
            if (!isSet) return;
            
            // Convert world position to screen position
            if (!World3DToScreen2D(markerPosition, out float screenX, out float screenY))
            {
                // Position is behind camera or off-screen, still draw at edge
                return;
            }
            
            // Draw X shape using native text drawing (ensures visibility through everything)
            DrawScreenX(screenX, screenY, SCREEN_SIZE, MarkerColor);
        }
        
        /// <summary>
        /// Converts a 3D world position to 2D screen coordinates.
        /// </summary>
        private static bool World3DToScreen2D(Vector3 worldPos, out float screenX, out float screenY)
        {
            screenX = 0;
            screenY = 0;
            
            unsafe
            {
                float x = 0, y = 0;
                bool success = Function.Call<bool>(Hash.GET_SCREEN_COORD_FROM_WORLD_COORD,
                    worldPos.X, worldPos.Y, worldPos.Z,
                    &x, &y);
                
                if (success)
                {
                    screenX = x;
                    screenY = y;
                }
                return success;
            }
        }
        
        /// <summary>
        /// Draws an X shape at screen coordinates using native draw functions.
        /// </summary>
        private static void DrawScreenX(float x, float y, float size, Color color)
        {
            // Adjust for aspect ratio (screen coords are 0-1, but not square)
            float aspectRatio = Function.Call<float>(Hash.GET_ASPECT_RATIO, false);
            float sizeY = size;
            float sizeX = size / aspectRatio;
            
            // Draw two diagonal lines to form an X
            // Line 1: top-left to bottom-right (\)
            DrawScreenLine(x - sizeX, y - sizeY, x + sizeX, y + sizeY, color);
            // Line 2: top-right to bottom-left (/)
            DrawScreenLine(x + sizeX, y - sizeY, x - sizeX, y + sizeY, color);
        }
        
        /// <summary>
        /// Draws a line on screen using DRAW_RECT primitives (since there's no native screen line).
        /// </summary>
        private static void DrawScreenLine(float x1, float y1, float x2, float y2, Color color)
        {
            // Since GTA doesn't have a native 2D line function, we'll draw multiple small rects
            const int segments = 20;
            const float thickness = 0.0015f;
            
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float px = x1 + (x2 - x1) * t;
                float py = y1 + (y2 - y1) * t;
                
                // DRAW_RECT: x, y, width, height, r, g, b, a
                Function.Call(Hash.DRAW_RECT, px, py, thickness, thickness * 1.5f, 
                    color.R, color.G, color.B, color.A);
            }
        }
        
        public static bool IsSet => isSet;
        public static Vector3 Position => markerPosition;
    }
}
