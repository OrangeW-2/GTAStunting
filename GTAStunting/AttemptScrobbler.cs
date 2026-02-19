using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Manages scrobble mode - allows scrolling through recorded attempt data with physics frozen.
    /// </summary>
    public static class AttemptScrobbler
    {
        #region State

        /// <summary>
        /// Whether scrobble mode is currently active.
        /// </summary>
        public static bool IsActive { get; private set; }

        /// <summary>
        /// The attempt being scrobbled (from SavedAttempts).
        /// </summary>
        public static Attempt TargetAttempt { get; private set; }

        /// <summary>
        /// Index of the target attempt in SavedAttempts list.
        /// </summary>
        public static int AttemptIndex { get; private set; }

        /// <summary>
        /// Current position in the records list.
        /// </summary>
        public static int CurrentRecordIndex { get; private set; }

        /// <summary>
        /// Step size for seeking (number of records to skip per seek).
        /// </summary>
        public static int SeekStep { get; set; } = 2;

        private static Vector3 savedPosition;
        private static Vector3 savedRotation;
        private static Vector3 savedVelocity;
        private static bool wasRecording;

        #endregion

        #region Public Methods

        /// <summary>
        /// Enters scrobble mode. Uses the most recent saved attempt.
        /// </summary>
        public static void Enter()
        {
            if (IsActive)
            {
                Exit(restoreOriginalState: false); // Toggle off
                return;
            }

            if (SpeedTracker.SavedAttempts.Count == 0)
            {
                GTAS.Notify("No saved ghosts to scrobble. Press F8 to save a ghost first.");
                return;
            }

            AttemptIndex = SpeedTracker.SavedAttempts.Count - 1;
            TargetAttempt = SpeedTracker.SavedAttempts[AttemptIndex];

            if (TargetAttempt.Records.Count == 0)
            {
                GTAS.Notify("Selected ghost has no data to scrobble.");
                return;
            }

            Ped ped = Game.Player?.Character;
            if (ped != null && !ped.IsInVehicle() && ped.LastVehicle != null && ped.LastVehicle.Exists())
            {
                ped.SetIntoVehicle(ped.LastVehicle, VehicleSeat.Driver);
            }

            Entity entity = GTAS.GetControlledEntity();
            if (entity != null)
            {
                savedPosition = entity.Position;
                savedRotation = entity.Rotation;
                savedVelocity = entity.Velocity;
            }

            wasRecording = SpeedTracker.IsRecording;
            if (wasRecording)
            {
                SpeedTracker.StopRecording();
            }

            CurrentRecordIndex = 0;
            IsActive = true;

            FreezeEntity(true);
            ApplyCurrentState();

            GTAS.Notify($"Scrobble ON - Ghost #{AttemptIndex + 1} (0.00s) [LArrow/RArrow to seek, / to exit]");
            GTAS.Notify($"Press Shift or CTRL + LArrow/RArrow for fine seek");
        }

        /// <summary>
        /// Exits scrobble mode.
        /// </summary>
        /// <param name="restoreOriginalState">If true, returns to position before scrobbling started.</param>
        public static void Exit(bool restoreOriginalState = false, bool skipSetup = false)
        {
            if (!IsActive) return;

            IsActive = false;
            TargetAttempt = null;

            FreezeEntity(false);

            if (skipSetup)
            {
                GTAS.Notify("Scrobble OFF");
                return;
            }

            Ped ped = Game.Player?.Character;
            Vehicle v = null;

            if (ped != null)
            {
                if (ped.IsInVehicle())
                {
                    v = ped.CurrentVehicle;
                }
                else if (ped.LastVehicle != null && ped.LastVehicle.Exists())
                {
                    v = ped.LastVehicle;
                    ped.SetIntoVehicle(v, VehicleSeat.Driver);
                }

                if (v != null)
                {
                    v.Repair();
                    v.Wash();
                }
            }

            if (restoreOriginalState)
            {
                Entity entity = GTAS.GetControlledEntity();
                if (entity != null)
                {
                    entity.Position = savedPosition;
                    entity.Rotation = savedRotation;
                    entity.Velocity = savedVelocity;
                }

                if (v != null)
                {
                    v.IsEngineRunning = true;
                    Function.Call(Hash.SET_VEHICLE_ENGINE_ON, v.Handle, true, true, false);
                    Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, v.Handle, 0.01f);
                    Function.Call(Hash.SET_VEHICLE_HANDBRAKE, v.Handle, false);
                }

                GTAS.Notify("Scrobble CANCELLED - Returned to original position");
            }
            else
            {
                // Apply velocity from current record for momentum restoration
                ApplyVelocityFromCurrentRecord();
                
                if (v != null)
                {
                    v.IsEngineRunning = true;
                    Function.Call(Hash.SET_VEHICLE_ENGINE_ON, v.Handle, true, true, false);
                    Entity entity = GTAS.GetControlledEntity();
                    float speed = entity != null ? entity.Velocity.Length() : 0f;
                    Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, v.Handle, Math.Max(speed, 0.01f));
                    if (entity != null) entity.Velocity = entity.Velocity;
                    Function.Call(Hash.SET_VEHICLE_HANDBRAKE, v.Handle, false);
                }

                SpeedTracker.StartRecording();
                GhostRecorder.StartPlayback();
                GTAS.RestartActionReplay();
                
                GTAS.Notify("Scrobble OFF - Momentum restored");
            }

            if (restoreOriginalState && wasRecording)
            {
                SpeedTracker.StartRecording();
            }
        }

        /// <summary>
        /// Seeks forward in the attempt records.
        /// </summary>
        public static void SeekForward()
        {
            if (!IsActive || TargetAttempt == null) return;

            CurrentRecordIndex = Math.Min(CurrentRecordIndex + SeekStep, TargetAttempt.Records.Count - 1);
            ApplyCurrentState();
        }

        /// <summary>
        /// Seeks backward in the attempt records.
        /// </summary>
        public static void SeekBackward()
        {
            if (!IsActive || TargetAttempt == null) return;

            CurrentRecordIndex = Math.Max(CurrentRecordIndex - SeekStep, 0);
            ApplyCurrentState();
        }

        /// <summary>
        /// Jumps to a specific record index.
        /// </summary>
        public static void SeekToIndex(int index)
        {
            if (!IsActive || TargetAttempt == null) return;

            CurrentRecordIndex = Math.Max(0, Math.Min(index, TargetAttempt.Records.Count - 1));
            ApplyCurrentState();
        }

        private static float lastSeekTime = 0f;
        private const float SEEK_COOLDOWN = 0.05f;

        /// <summary>
        /// Called every frame to handle scrobble input.
        /// </summary>
        public static void Update()
        {
            if (!IsActive) return;

            FreezeEntity(true);

            float currentTime = (float)Game.GameTime / 1000f;
            bool canSeek = (currentTime - lastSeekTime) >= SEEK_COOLDOWN;

            // Check if arrow keys are held
            bool leftHeld = Game.IsKeyPressed(System.Windows.Forms.Keys.Left) || 
                            Game.IsControlPressed(GTA.Control.PhoneLeft);
            bool rightHeld = Game.IsKeyPressed(System.Windows.Forms.Keys.Right) || 
                             Game.IsControlPressed(GTA.Control.PhoneRight);

            bool shiftHeld = Game.IsKeyPressed(System.Windows.Forms.Keys.ShiftKey);
            SeekStep = shiftHeld ? 1 : 40;
            if (canSeek && leftHeld)
            {
                SeekBackward();
                lastSeekTime = currentTime;
            }
            if (canSeek && rightHeld)
            {
                SeekForward();
                lastSeekTime = currentTime;
            }
        }

        /// <summary>
        /// Draws the scrobble UI overlay.
        /// </summary>
        public static void Draw()
        {
            if (!IsActive || TargetAttempt == null) return;

            SpeedRecord record = TargetAttempt.Records[CurrentRecordIndex];
            float time = record.Time;
            float duration = TargetAttempt.Duration;
            float progress = duration > 0 ? time / duration : 0;

            string timeText = $"SCROBBLE: {time:F2}s / {duration:F2}s";
            GTAS.DrawText(timeText, 0.5f, 0.92f, 0.4f, 255, 255, 0);

            // Draw progress bar
            float barX = 0.5f;
            float barY = 0.95f;
            float barWidth = 0.3f;
            Function.Call(Hash.DRAW_RECT, barX, barY, barWidth, 0.01f, 50, 50, 50, 200);
            float progressWidth = barWidth * progress;
            Function.Call(Hash.DRAW_RECT, barX - (barWidth - progressWidth) / 2, barY, progressWidth, 0.01f, 255, 255, 0, 255);
        }

        #endregion

        #region Private Methods

        private static void FreezeEntity(bool freeze)
        {
            Entity entity = GTAS.GetControlledEntity();
            if (entity == null) return;

            Function.Call(Hash.FREEZE_ENTITY_POSITION, entity.Handle, freeze);
            entity.IsCollisionEnabled = !freeze;
            Function.Call(Hash.SET_ENTITY_HAS_GRAVITY, entity.Handle, !freeze);
            
            if (freeze)
            {
                entity.Velocity = Vector3.Zero;
            }
        }

        private static void ApplyCurrentState()
        {
            if (TargetAttempt == null || CurrentRecordIndex >= TargetAttempt.Records.Count) return;

            SpeedRecord record = TargetAttempt.Records[CurrentRecordIndex];
            Entity entity = GTAS.GetControlledEntity();
            if (entity == null) return;

            Function.Call((Hash)0xFE43368D2AA4F2FC, record.Position.X, record.Position.Y); // LOAD_SCENE

            if (entity.IsCollisionEnabled)
                entity.IsCollisionEnabled = false;
            Function.Call(Hash.SET_ENTITY_HAS_GRAVITY, entity.Handle, false);
            Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, entity.Handle,
                record.Position.X, record.Position.Y, record.Position.Z, 0, 0, 0);
            if (record.Rotation != Vector3.Zero)
            {
                entity.Rotation = record.Rotation;
            }
        }

        private static void ApplyVelocityFromCurrentRecord()
        {
            if (TargetAttempt == null || CurrentRecordIndex >= TargetAttempt.Records.Count) return;

            SpeedRecord record = TargetAttempt.Records[CurrentRecordIndex];
            Entity entity = GTAS.GetControlledEntity();
            if (entity == null) return;

            if (record.Velocity != Vector3.Zero)
            {
                entity.Velocity = record.Velocity;
            }

            if (record.AngularVelocity != Vector3.Zero)
            {
                Function.Call(Hash.SET_ENTITY_ANGULAR_VELOCITY, entity.Handle, 
                    record.AngularVelocity.X, record.AngularVelocity.Y, record.AngularVelocity.Z);
            }
        }


        #endregion
    }
}
