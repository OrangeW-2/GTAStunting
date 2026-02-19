using System;
using System.IO;
using System.Globalization;
using GTA;
using GTA.Math;

namespace GTAStunting
{
    /// <summary>
    /// Represents a saved checkpoint position within a scrobbled attempt.
    /// </summary>
    public class ScrobbleCheckpoint
    {
        /// <summary>
        /// Index of the attempt in SavedAttempts list.
        /// </summary>
        public int AttemptIndex { get; set; }

        /// <summary>
        /// Index of the record within the attempt.
        /// </summary>
        public int RecordIndex { get; set; }

        /// <summary>
        /// Timestamp of the checkpoint (for display purposes).
        /// </summary>
        public float Time { get; set; }

        /// <summary>
        /// Position at the checkpoint.
        /// </summary>
        public Vector3 Position { get; set; }

        /// <summary>
        /// Rotation at the checkpoint.
        /// </summary>
        public Vector3 Rotation { get; set; }

        /// <summary>
        /// Velocity at the checkpoint.
        /// </summary>
        public Vector3 Velocity { get; set; }

        /// <summary>
        /// Angular velocity at the checkpoint.
        /// </summary>
        public Vector3 AngularVelocity { get; set; }

        /// <summary>
        /// Camera relative heading (yaw) at the checkpoint.
        /// </summary>
        public float CameraRelativeHeading { get; set; }

        /// <summary>
        /// Camera relative pitch at the checkpoint.
        /// </summary>
        public float CameraRelativePitch { get; set; }

        private static readonly string CheckpointFile = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "scrobble_checkpoint.csv");

        /// <summary>
        /// Saves the checkpoint to file.
        /// </summary>
        public void SaveToFile()
        {
            try
            {
                string data = string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13}",
                    AttemptIndex, RecordIndex, Time,
                    Position.X, Position.Y, Position.Z,
                    Rotation.X, Rotation.Y, Rotation.Z,
                    Velocity.X, Velocity.Y, Velocity.Z,
                    AngularVelocity.X, AngularVelocity.Y);
                data += string.Format(CultureInfo.InvariantCulture, ",{0},{1},{2}", 
                    AngularVelocity.Z, CameraRelativeHeading, CameraRelativePitch);
                
                File.WriteAllText(CheckpointFile, data);
            }
            catch (Exception ex)
            {
                GTAS.Notify("Failed to save checkpoint: " + ex.Message);
            }
        }

        /// <summary>
        /// Loads a checkpoint from file.
        /// </summary>
        /// <returns>The loaded checkpoint, or null if none exists or load failed.</returns>
        public static ScrobbleCheckpoint LoadFromFile()
        {
            if (!File.Exists(CheckpointFile))
            {
                return null;
            }

            try
            {
                string data = File.ReadAllText(CheckpointFile);
                string[] parts = data.Split(',');

                if (parts.Length < 15)
                {
                    return null;
                }

                var checkpoint = new ScrobbleCheckpoint
                {
                    AttemptIndex = int.Parse(parts[0], CultureInfo.InvariantCulture),
                    RecordIndex = int.Parse(parts[1], CultureInfo.InvariantCulture),
                    Time = float.Parse(parts[2], CultureInfo.InvariantCulture),
                    Position = new Vector3(
                        float.Parse(parts[3], CultureInfo.InvariantCulture),
                        float.Parse(parts[4], CultureInfo.InvariantCulture),
                        float.Parse(parts[5], CultureInfo.InvariantCulture)),
                    Rotation = new Vector3(
                        float.Parse(parts[6], CultureInfo.InvariantCulture),
                        float.Parse(parts[7], CultureInfo.InvariantCulture),
                        float.Parse(parts[8], CultureInfo.InvariantCulture)),
                    Velocity = new Vector3(
                        float.Parse(parts[9], CultureInfo.InvariantCulture),
                        float.Parse(parts[10], CultureInfo.InvariantCulture),
                        float.Parse(parts[11], CultureInfo.InvariantCulture)),
                    AngularVelocity = new Vector3(
                        float.Parse(parts[12], CultureInfo.InvariantCulture),
                        float.Parse(parts[13], CultureInfo.InvariantCulture),
                        float.Parse(parts[14], CultureInfo.InvariantCulture)),
                    CameraRelativeHeading = 0f,
                    CameraRelativePitch = 0f
                };
                
                if (parts.Length >= 17)
                {
                    checkpoint.CameraRelativeHeading = float.Parse(parts[15], CultureInfo.InvariantCulture);
                    checkpoint.CameraRelativePitch = float.Parse(parts[16], CultureInfo.InvariantCulture);
                }
                
                return checkpoint;
            }
            catch (Exception ex)
            {
                GTAS.Notify("Failed to load checkpoint: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Creates a checkpoint from the current scrobble state.
        /// </summary>
        public static ScrobbleCheckpoint CreateFromCurrentState()
        {
            if (!AttemptScrobbler.IsActive || AttemptScrobbler.TargetAttempt == null)
            {
                return null;
            }

            SpeedRecord record = AttemptScrobbler.TargetAttempt.Records[AttemptScrobbler.CurrentRecordIndex];

            float camHeading = GTA.Native.Function.Call<float>(GTA.Native.Hash.GET_GAMEPLAY_CAM_RELATIVE_HEADING);
            float camPitch = GTA.Native.Function.Call<float>(GTA.Native.Hash.GET_GAMEPLAY_CAM_RELATIVE_PITCH);

            return new ScrobbleCheckpoint
            {
                AttemptIndex = AttemptScrobbler.AttemptIndex,
                RecordIndex = AttemptScrobbler.CurrentRecordIndex,
                Time = record.Time,
                Position = record.Position,
                Rotation = record.Rotation,
                Velocity = record.Velocity,
                AngularVelocity = record.AngularVelocity,
                CameraRelativeHeading = camHeading,
                CameraRelativePitch = camPitch
            };
        }

        /// <summary>
        /// Saves the current scrobble position as a checkpoint.
        /// </summary>
        public static void SaveCurrentPosition()
        {
            if (!AttemptScrobbler.IsActive)
            {
                GTAS.Notify("Must be in scrobble mode (/) to save checkpoint.");
                return;
            }

            ScrobbleCheckpoint checkpoint = CreateFromCurrentState();
            if (checkpoint != null)
            {
                checkpoint.SaveToFile();
                GTAS.Notify($"Checkpoint saved at {checkpoint.Time:F2}s");
            }
        }

        /// <summary>
        /// Loads and applies the saved checkpoint directly (teleports with momentum, no scrobble mode).
        /// </summary>
        public static void LoadSavedCheckpoint()
        {
            ScrobbleCheckpoint checkpoint = LoadFromFile();
            if (checkpoint == null)
            {
                GTAS.Notify("No saved checkpoint found.");
                return;
            }

            if (AttemptScrobbler.IsActive)
            {
                AttemptScrobbler.Exit(restoreOriginalState: false, skipSetup: true);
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

            }

            if (v != null)
            {
                v.Repair();
                v.Wash();

                GTA.Native.Function.Call((GTA.Native.Hash)0xFE43368D2AA4F2FC, checkpoint.Position.X, checkpoint.Position.Y); // LOAD_SCENE

                float speed = checkpoint.Velocity.Length();
                var pt = new Teleporter.TeleportPoint
                {
                    Position = checkpoint.Position,
                    Rotation = checkpoint.Rotation,
                    Quaternion = GTA.Math.Quaternion.Identity,
                    RotationVelocity = checkpoint.AngularVelocity,
                    Velocity = checkpoint.Velocity,
                    Speed = speed,
                    Roll = 0f,
                    Pitch = 0f,
                    SteeringAngle = 0f,
                    CameraRelativeHeading = checkpoint.CameraRelativeHeading,
                    CameraRelativePitch = checkpoint.CameraRelativePitch,
                    IsSet = true
                };

                Teleporter.TeleportVehicle(v, pt);

                Teleporter.speedTeleportVehicle = null;
                Teleporter.speedTeleportFixFrames = 0;
            }
            else
            {
                Ped pedEntity = Game.Player?.Character;
                if (pedEntity != null)
                {
                    GTA.Native.Function.Call((GTA.Native.Hash)0xFE43368D2AA4F2FC, checkpoint.Position.X, checkpoint.Position.Y); // LOAD_SCENE
                    pedEntity.Position = checkpoint.Position;
                    pedEntity.Rotation = checkpoint.Rotation;
                }
            }

            SpeedTracker.StartRecording();
            GhostRecorder.StartPlayback();
            GTAS.RestartActionReplay();

            GTA.Native.Function.Call(GTA.Native.Hash.SET_GAMEPLAY_CAM_RELATIVE_HEADING, checkpoint.CameraRelativeHeading);
            GTA.Native.Function.Call(GTA.Native.Hash.SET_GAMEPLAY_CAM_RELATIVE_PITCH, checkpoint.CameraRelativePitch, 1f);

            GTAS.Notify($"Checkpoint loaded at {checkpoint.Time:F2}s (with momentum)");
        }
    }
}
