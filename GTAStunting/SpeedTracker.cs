using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Tracks player speed over time for graph visualization and ghost recording.
    /// Manages recording sessions, attempt history, and CSV import/export.
    /// </summary>
    public static class SpeedTracker
    {
        #region State

        public static bool IsRecording { get; private set; }
        public static List<Attempt> SavedAttempts { get; private set; }
        public static List<Attempt> SessionAttempts { get; private set; } = new List<Attempt>();
        
        private static Attempt currentAttempt;
        private static float startTime;

        #endregion

        #region Properties

        /// <summary>
        /// The currently recording attempt (null if not recording).
        /// </summary>
        public static Attempt CurrentAttempt => currentAttempt;

        /// <summary>
        /// Time elapsed in the current recording attempt.
        /// </summary>
        public static float CurrentAttemptTime
        {
            get
            {
                if (currentAttempt != null && currentAttempt.Records.Count > 0)
                    return currentAttempt.Records[currentAttempt.Records.Count - 1].Time;
                return 0f;
            }
        }

        #endregion

        #region Static Constructor

        static SpeedTracker()
        {
            SavedAttempts = new List<Attempt>();
            SessionAttempts = new List<Attempt>();
        }

        #endregion

        #region Recording

        /// <summary>
        /// Starts a new recording session. If already recording, finalizes the current attempt first.
        /// </summary>
        public static void StartRecording()
        {
            startTime = (float)Game.GameTime / 1000f;

            if (IsRecording && currentAttempt != null)
            {
                try { FinalizeCurrentAttempt(); } catch { }
            }

            currentAttempt = new Attempt();
            IsRecording = true;
        }

        /// <summary>
        /// Stops the current recording session.
        /// </summary>
        public static void StopRecording()
        {
            if (!IsRecording || currentAttempt == null) return;

            try { FinalizeCurrentAttempt(); } catch { }
            currentAttempt = null;
            IsRecording = false;
        }

        /// <summary>
        /// Records current position, speed, and input state. Called every frame from GTAS.OnTick.
        /// </summary>
        public static void RecordTick()
        {
            if (!IsRecording || currentAttempt == null) return;

            float currentTime = (float)Game.GameTime / 1000f - startTime;

            Player player = Game.Player;
            if (player == null || !player.Character.Exists()) return;

            Vehicle vehicle = player.Character.CurrentVehicle;
            Vector3 pos;
            Vector3 rotation;
            Vector3 velocity;
            Vector3 angularVelocity;
            float speed;
            float height;

            if (vehicle != null && vehicle.Exists())
            {
                speed = vehicle.Speed;
                height = vehicle.Position.Z;
                pos = vehicle.Position;
                rotation = vehicle.Rotation;
                velocity = vehicle.Velocity;
                angularVelocity = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION_VELOCITY, vehicle.Handle);
            }
            else
            {
                speed = player.Character.Velocity.Length();
                height = player.Character.Position.Z;
                pos = player.Character.Position;
                rotation = player.Character.Rotation;
                velocity = player.Character.Velocity;
                angularVelocity = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION_VELOCITY, player.Character.Handle);
            }

            byte leanState = 0;
            if (vehicle != null && vehicle.Exists())
            {
                float leanInput = Game.GetControlValueNormalized(GTA.Control.VehicleMoveUpDown);
                if (leanInput > 0.3f) leanState = 1; // Forward
                else if (leanInput < -0.3f) leanState = 2; // Back
            }

            currentAttempt.Records.Add(new SpeedRecord(currentTime, speed, height, pos, leanState, rotation, velocity, angularVelocity));
            if (speed > currentAttempt.MaxSpeed)
                currentAttempt.MaxSpeed = speed;
        }

        private static void FinalizeCurrentAttempt()
        {
            if (currentAttempt == null || currentAttempt.Records.Count == 0) return;

            currentAttempt.Finish();
            if (currentAttempt.Records.Count > 30)
                SessionAttempts.Add(currentAttempt);
        }

        #endregion

        #region Ghost Management

        /// <summary>
        /// Clears all saved ghosts and session attempts.
        /// </summary>
        public static void ClearAttempts()
        {
            SessionAttempts.Clear();
            SavedAttempts.Clear();
            GTAS.Notify("All attempts and ghosts cleared.");
        }

        /// <summary>
        /// Saves the most recent session attempt as a ghost (max 3 saved).
        /// </summary>
        public static void SaveLastAttempt()
        {
            if (SessionAttempts.Count == 0)
            {
                GTAS.Notify("No recent attempts to save.");
                return;
            }

            Attempt last = SessionAttempts[SessionAttempts.Count - 1];
            if (SavedAttempts.Count >= 3)
                SavedAttempts.RemoveAt(0);

            SavedAttempts.Add(last);
            GTAS.Notify($"Ghost #{SavedAttempts.Count} Saved (Max: {last.MaxSpeed * 3.6f:F0} km/h)");
        }

        #endregion

        #region Import/Export

        /// <summary>
        /// Exports saved ghosts to a CSV file.
        /// </summary>
        public static void ExportToCSV()
        {
            if (SavedAttempts.Count == 0)
            {
                GTAS.Notify("No Saved Ghosts (F8) to export!");
                return;
            }

            string filename = $"stunt_ghosts_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, filename);

            try
            {
                int maxRecords = 0;
                foreach (Attempt attempt in SavedAttempts)
                {
                    if (attempt.Records.Count > maxRecords)
                        maxRecords = attempt.Records.Count;
                }

                using (StreamWriter writer = new StreamWriter(path))
                {
                    string header = "Time";
                    for (int i = 0; i < SavedAttempts.Count; i++)
                        header += $",Spd_{i + 1},X_{i + 1},Y_{i + 1},Z_{i + 1},Lean_{i + 1},RotX_{i + 1},RotY_{i + 1},RotZ_{i + 1},VelX_{i + 1},VelY_{i + 1},VelZ_{i + 1},AngX_{i + 1},AngY_{i + 1},AngZ_{i + 1}";
                    writer.WriteLine(header);

                    for (int row = 0; row < maxRecords; row++)
                    {
                        float time = 0f;
                        for (int t = 0; t < SavedAttempts.Count; t++)
                        {
                            if (row < SavedAttempts[t].Records.Count)
                            {
                                time = SavedAttempts[t].Records[row].Time;
                                break;
                            }
                        }
                        string line = time.ToString("F4", CultureInfo.InvariantCulture);

                        for (int col = 0; col < SavedAttempts.Count; col++)
                        {
                            if (row < SavedAttempts[col].Records.Count)
                            {
                                SpeedRecord rec = SavedAttempts[col].Records[row];
                                line += string.Format(CultureInfo.InvariantCulture, 
                                    ",{0:F4},{1:F6},{2:F6},{3:F6},{4},{5:F6},{6:F6},{7:F6},{8:F6},{9:F6},{10:F6},{11:F6},{12:F6},{13:F6}", 
                                    rec.Speed, rec.Position.X, rec.Position.Y, rec.Position.Z, rec.LeanState,
                                    rec.Rotation.X, rec.Rotation.Y, rec.Rotation.Z,
                                    rec.Velocity.X, rec.Velocity.Y, rec.Velocity.Z,
                                    rec.AngularVelocity.X, rec.AngularVelocity.Y, rec.AngularVelocity.Z);
                            }
                            else
                            {
                                line += ",,,,,,,,,,,,,,";
                            }
                        }
                        writer.WriteLine(line);
                    }
                }

                GTAS.Notify($"Exported {SavedAttempts.Count} ghosts to {filename}");
            }
            catch (Exception ex)
            {
                GTAS.Notify("Export failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Imports ghosts from a CSV file.
        /// </summary>
        public static void ImportFromCSV(string filename)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, filename);
            if (!File.Exists(path))
            {
                path += ".csv";
                if (!File.Exists(path))
                {
                    GTAS.Notify("File not found: " + filename);
                    return;
                }
            }

            try
            {
                string[] lines = File.ReadAllLines(path);
                if (lines.Length < 2) return;

                int columnCount = lines[0].Split(',').Length;
                
                // Determine format: v1=4cols (no lean), v2=5cols (with lean), v3=14cols (full state)
                int ghostCount = 0;
                int colsPerGhost = 4;
                
                if ((columnCount - 1) % 14 == 0)
                {
                    colsPerGhost = 14;
                    ghostCount = (columnCount - 1) / 14;
                }
                else if ((columnCount - 1) % 5 == 0)
                {
                    colsPerGhost = 5;
                    ghostCount = (columnCount - 1) / 5;
                }
                else if ((columnCount - 1) % 4 == 0)
                {
                    colsPerGhost = 4;
                    ghostCount = (columnCount - 1) / 4;
                }
                
                if (ghostCount <= 0)
                {
                    GTAS.Notify("Invalid CSV format");
                    return;
                }
                if (ghostCount > 3) ghostCount = 3;

                List<Attempt> imported = new List<Attempt>();
                for (int i = 0; i < ghostCount; i++)
                    imported.Add(new Attempt());

                for (int row = 1; row < lines.Length; row++)
                {
                    string[] values = lines[row].Split(',');
                    if (values.Length < columnCount || !float.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
                        continue;

                    for (int g = 0; g < ghostCount; g++)
                    {
                        int baseIdx = 1 + g * colsPerGhost;
                        string speedStr = values[baseIdx];
                        if (string.IsNullOrWhiteSpace(speedStr)) continue;

                        float speed = float.Parse(speedStr, CultureInfo.InvariantCulture);
                        float x = float.Parse(values[baseIdx + 1], CultureInfo.InvariantCulture);
                        float y = float.Parse(values[baseIdx + 2], CultureInfo.InvariantCulture);
                        float z = float.Parse(values[baseIdx + 3], CultureInfo.InvariantCulture);
                        byte lean = 0;
                        Vector3 rotation = Vector3.Zero;
                        Vector3 velocity = Vector3.Zero;
                        Vector3 angularVelocity = Vector3.Zero;
                        
                        if (colsPerGhost >= 5 && baseIdx + 4 < values.Length)
                        {
                            byte.TryParse(values[baseIdx + 4], out lean);
                        }
                        
                        if (colsPerGhost >= 14 && baseIdx + 13 < values.Length)
                        {
                            float.TryParse(values[baseIdx + 5], NumberStyles.Float, CultureInfo.InvariantCulture, out float rotX);
                            float.TryParse(values[baseIdx + 6], NumberStyles.Float, CultureInfo.InvariantCulture, out float rotY);
                            float.TryParse(values[baseIdx + 7], NumberStyles.Float, CultureInfo.InvariantCulture, out float rotZ);
                            rotation = new Vector3(rotX, rotY, rotZ);

                            float.TryParse(values[baseIdx + 8], NumberStyles.Float, CultureInfo.InvariantCulture, out float velX);
                            float.TryParse(values[baseIdx + 9], NumberStyles.Float, CultureInfo.InvariantCulture, out float velY);
                            float.TryParse(values[baseIdx + 10], NumberStyles.Float, CultureInfo.InvariantCulture, out float velZ);
                            velocity = new Vector3(velX, velY, velZ);

                            float.TryParse(values[baseIdx + 11], NumberStyles.Float, CultureInfo.InvariantCulture, out float angX);
                            float.TryParse(values[baseIdx + 12], NumberStyles.Float, CultureInfo.InvariantCulture, out float angY);
                            float.TryParse(values[baseIdx + 13], NumberStyles.Float, CultureInfo.InvariantCulture, out float angZ);
                            angularVelocity = new Vector3(angX, angY, angZ);
                        }
                        
                        Vector3 pos = new Vector3(x, y, z);
                        imported[g].Records.Add(new SpeedRecord(time, speed, z, pos, lean, rotation, velocity, angularVelocity));
                        
                        if (speed > imported[g].MaxSpeed)
                            imported[g].MaxSpeed = speed;
                    }
                }

                SavedAttempts.Clear();
                foreach (Attempt attempt in imported)
                {
                    if (attempt.Records.Count > 0)
                    {
                        attempt.Finish();
                        SavedAttempts.Add(attempt);
                    }
                }

                if (SavedAttempts.Count > 0 && SavedAttempts[0].Records.Count > 0)
                {
                    SpeedRecord firstRecord = SavedAttempts[0].Records[0];
                    Vector3 startPos = firstRecord.Position;
                    Vector3 startRot = firstRecord.Rotation;
                    Function.Call((Hash)0xFE43368D2AA4F2FC, startPos.X, startPos.Y);

                    Ped player = Game.Player.Character;
                    if (player.IsInVehicle())
                    {
                        Vehicle v = player.CurrentVehicle;
                        v.Position = startPos;
                        if (startRot != Vector3.Zero)
                        {
                            v.Rotation = startRot;
                        }
                    }
                    else
                    {
                        player.Position = startPos;
                        if (startRot != Vector3.Zero)
                        {
                            player.Rotation = startRot;
                        }
                    }
                }

                GTAS.Notify($"Imported {SavedAttempts.Count} ghosts.");
            }
            catch (Exception ex)
            {
                GTAS.Notify("Import failed: " + ex.Message);
            }
        }

        #endregion
    }
}
