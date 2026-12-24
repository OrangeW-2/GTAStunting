using System;
using GTA;
using GTA.Math;
using System.Collections.Generic;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Handles saving and loading player/vehicle positions with velocity.
    /// </summary>
    public static class Teleporter
    {
        /// <summary>
        /// Holds all teleport data for a single saved point.
        /// </summary>
        public struct TeleportPoint
        {
            public Vector3 Position;
            public Vector3 Rotation; // Euler
            public Quaternion Quaternion;
            public Vector3 RotationVelocity;
            public Vector3 Velocity; // True velocity vector
            public float Speed;
            public float Roll;
            public float Pitch;
            public float SteeringAngle;
            public float CameraRelativeHeading;
            public float CameraRelativePitch;
            public bool IsSet;

            public TeleportPoint(Entity e)
            {
                if (e == null)
                {
                    Position = Vector3.Zero;
                    Rotation = Vector3.Zero;
                    Quaternion = Quaternion.Identity;
                    RotationVelocity = Vector3.Zero;
                    Velocity = Vector3.Zero;
                    Speed = 0f;
                    Roll = 0f;
                    Pitch = 0f;
                    SteeringAngle = 0f;
                    CameraRelativeHeading = 0f;
                    CameraRelativePitch = 0f;
                    IsSet = false;
                    return;
                }

                Position = e.Position;
                Rotation = e.Rotation;
                Velocity = e.Velocity;
                Speed = e.Velocity.Length();
                SteeringAngle = 0f;

                if (e is Vehicle v)
                {
                    SteeringAngle = v.SteeringAngle;
                }
                
                // Capture Kinematics
                // GET_ENTITY_QUATERNION
                float x = 0, y = 0, z = 0, w = 0;
                unsafe
                {
                    Function.Call(Hash.GET_ENTITY_QUATERNION, e, &x, &y, &z, &w);
                }
                Quaternion = new Quaternion(x, y, z, w);
                
                // GET_ENTITY_ROTATION_VELOCITY
                RotationVelocity = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION_VELOCITY, e);
                
                // GET_ENTITY_ROLL / PITCH
                Roll = Function.Call<float>((Hash)0x831E0242595560DF, e);
                Pitch = Function.Call<float>((Hash)0xD45DC2893621E1FE, e);

                // Capture camera state
                CameraRelativeHeading = Function.Call<float>(Hash.GET_GAMEPLAY_CAM_RELATIVE_HEADING);
                CameraRelativePitch = Function.Call<float>(Hash.GET_GAMEPLAY_CAM_RELATIVE_PITCH);

                IsSet = true;
            }
        }


        private static TeleportPoint mainPoint;
        private static Vehicle secondVehicle;
        public static TeleportPoint secondPoint = new TeleportPoint(null);
        private static bool hasSecondVehicle = false;
        public static int speedTeleportFixFrames = 0;
        public static Vehicle speedTeleportVehicle = null;
        public static int angleFixFrames = 0;
        public static Vehicle lastTeleportedVehicle = null;
        public static Vector3 savedRotationForFix;
        public static float savedSteeringAngleForFix;
        public static Vector3 savedPositionForFix;
        public static Vector3 savedVelocityForFix;
        public static bool fixIsStatic = true;

        private static int primaryAngleFixFrames = 0;
        private static Vehicle primaryTeleportedVehicle = null;
        private static Vector3 primarySavedRotationForFix;
        private static float primarySavedSteeringAngleForFix;
        private static Vector3 primarySavedPositionForFix;
        private static Vector3 primarySavedVelocityForFix;
        private static bool primaryFixIsStatic = true;

        public static int idx = 0;

        public static void Save(Entity entity)
        {
            Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true);
            
            mainPoint = new TeleportPoint(entity);
            GTAS.Notify("Position Saved!");
        }

        public static void Load(Ped ped)
        {
            if (!mainPoint.IsSet)
            {
                GTAS.Notify("Position has not been set!");
                return;
            }
            TeleportPoint pt = mainPoint;
            pt.Speed = 0;
            pt.Velocity = Vector3.Zero;
            pt.RotationVelocity = Vector3.Zero;

            LoadInternal(ped, pt);
            LoadSecondVehicle();
            GTAS.Notify("Pos Loaded");
        }

        public static void LoadWithSpeed(Ped ped)
        {
            if (!mainPoint.IsSet)
            {
                GTAS.Notify("Position has not been set!");
                return;
            }
            LoadInternal(ped, mainPoint);
            LoadSecondVehicle();
            GTAS.Notify($"Loaded ({(mainPoint.Speed * 3.6f):F0} KPH)");
        }

        public static void SaveSecondVehicle()
        {
            Ped player = Game.Player.Character;
            Vehicle current = player.CurrentVehicle;
            Vehicle[] nearby = World.GetNearbyVehicles(player.Position, 20f);

            Vehicle best = null;
            float closestDist = float.MaxValue;

            foreach (Vehicle v in nearby)
            {
                if (v == null || !v.Exists() || v == current) continue;

                float d = Vector3.Distance(player.Position, v.Position);
                if (d < closestDist)
                {
                    closestDist = d;
                    best = v;
                }
            }

            if (best != null)
            {
                secondVehicle = best;
                hasSecondVehicle = true;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, best, true, true);
                GTAS.Notify($"Second Vehicle Saved: {best.LocalizedName}");
            }
            else
            {
                GTAS.Notify("No nearby vehicle found!");
            }
        }

        public static void SaveSecondPosition()
        {
            if (!hasSecondVehicle || secondVehicle == null || !secondVehicle.Exists())
            {
                GTAS.Notify("No second vehicle set!");
                return;
            }
            secondPoint = new TeleportPoint(secondVehicle);
            GTAS.Notify("Second Vehicle Position Saved!");
        }

        // Returns status string
        private static void LoadSecondVehicle()
        {
            if (!secondPoint.IsSet) return;

            if (secondVehicle == null || !secondVehicle.Exists())
            {
                GTAS.Notify("2nd Vehicle Invalid");
                return;
            }

            TeleportPoint pt = secondPoint;
            pt.Velocity = Vector3.Zero;
            pt.RotationVelocity = Vector3.Zero;
            pt.Speed = 0;

            TeleportVehicle(secondVehicle, pt);

            if (secondVehicle.IsDead)
            {
                secondVehicle.Repair();
                secondVehicle.Wash();
            }
        }

        public static Vehicle GetVehicle(Ped ped)
        {
            if (ped.CurrentVehicle != null) return ped.CurrentVehicle;
            if (ped.LastVehicle != null) return ped.LastVehicle;
            return null;
        }

        private static string LoadInternal(Ped ped, TeleportPoint pt)
        {
            Vehicle v = null;
            string result = "Pos Loaded";

            if (ped.IsInVehicle())
            {
                v = ped.CurrentVehicle;
            }
            else if (ped.LastVehicle != null && ped.LastVehicle.Exists())
            {
                v = ped.LastVehicle;
                ped.SetIntoVehicle(v, VehicleSeat.Driver);
            }

            SpeedTracker.StartRecording();
            GhostRecorder.StartPlayback();

            if (v != null)
            {
                v.Repair();
                v.Wash();
                Function.Call(Hash.STOP_ENTITY_FIRE, v.Handle);
                Function.Call(Hash.STOP_ENTITY_FIRE, ped.Handle);
                
                TeleportVehicle(v, pt);
                VehicleAbilityRefill.Refill(v);

                primaryTeleportedVehicle = lastTeleportedVehicle;
                primaryAngleFixFrames = angleFixFrames;
                primarySavedRotationForFix = savedRotationForFix;
                primarySavedSteeringAngleForFix = savedSteeringAngleForFix;
                primarySavedPositionForFix = savedPositionForFix;
                primarySavedVelocityForFix = savedVelocityForFix;
                primaryFixIsStatic = fixIsStatic;
                
                lastTeleportedVehicle = null;
                angleFixFrames = 0;
            }
            else
            {
                ped.Position = pt.Position;
                ped.Rotation = pt.Rotation;
            }

            GTAS.RestartActionReplay();

            Function.Call(Hash.SET_GAMEPLAY_CAM_RELATIVE_HEADING, pt.CameraRelativeHeading);
            Function.Call(Hash.SET_GAMEPLAY_CAM_RELATIVE_PITCH, pt.CameraRelativePitch, 1f);

            return result;
        }

        public static void TeleportVehicle(Vehicle v, TeleportPoint pt)
        {
            bool isStatic = (pt.Speed == 0);
            Function.Call(Hash.SET_ENTITY_VELOCITY, v, 0f, 0f, 0f);
            Function.Call((Hash)0x8339643499D1222E, v, 0f, 0f, 0f); // SET_ENTITY_ANGULAR_VELOCITY
            v.IsCollisionEnabled = false;

            if (isStatic)
            {
                v.IsPositionFrozen = true;
            }
            
            v.Position = pt.Position;
            Function.Call(Hash.SET_ENTITY_ROTATION, v, pt.Rotation.X, pt.Rotation.Y, pt.Rotation.Z, 2, true);
            v.Rotation = pt.Rotation;
            if (!isStatic)
            {
                float forwardSpeed = Vector3.Dot(pt.Velocity, v.ForwardVector);
                Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, v, forwardSpeed);
                v.Velocity = pt.Velocity;
                Function.Call((Hash)0x8339643499D1222E, v, pt.RotationVelocity.X, pt.RotationVelocity.Y, pt.RotationVelocity.Z);
            }
            else
            {
                v.Velocity = Vector3.Zero;
                Function.Call(Hash.SET_ENTITY_VELOCITY, v, 0f, 0f, 0f);
            }
            
            // Note: Damage prevention is handled by Toggle Vulnerable (L key)

            v.IsCollisionEnabled = true;
            
            lastTeleportedVehicle = v;
            savedRotationForFix = pt.Rotation;
            savedSteeringAngleForFix = pt.SteeringAngle;
            savedPositionForFix = pt.Position;
            savedVelocityForFix = isStatic ? Vector3.Zero : pt.Velocity;
            
            fixIsStatic = isStatic;
            angleFixFrames = isStatic ? 10 : 0;
        }

        public static void OnTick()
        {
            VehicleAbilityRefill.OnTick();

            if (speedTeleportFixFrames > 0)
            {
                speedTeleportFixFrames--;
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)GTA.Control.VehicleAccelerate, true);
                Function.Call(Hash.SET_CONTROL_VALUE_NEXT_FRAME, 0, (int)GTA.Control.VehicleBrake, 1.0f);
            }

            if (primaryAngleFixFrames > 0)
            {
                primaryAngleFixFrames--;
                Vehicle vFix = primaryTeleportedVehicle;
                
                if (vFix != null && vFix.Exists())
                {
                    vFix.Position = primarySavedPositionForFix;
                    vFix.Rotation = primarySavedRotationForFix;
                    vFix.SteeringAngle = primarySavedSteeringAngleForFix;

                    if (primaryFixIsStatic)
                    {
                        vFix.IsPositionFrozen = true;
                        vFix.Velocity = Vector3.Zero;
                        vFix.RotationVelocity = Vector3.Zero;
                        Function.Call(Hash.SET_ENTITY_VELOCITY, vFix, 0f, 0f, 0f);
                    }
                    else
                    {
                        vFix.Velocity = primarySavedVelocityForFix;
                        vFix.RotationVelocity = Vector3.Zero;
                    }
                }

                // Finalize on last frame
                if (primaryAngleFixFrames == 0)
                {
                    if (vFix != null && vFix.Exists())
                    {
                        if (primaryFixIsStatic)
                        {
                            vFix.IsPositionFrozen = false;
                        }
                        else
                        {
                            // Re-engage drivetrain after 10 frames of direct velocity sets
                            // (property-based velocity sets bypass the drivetrain, leaving it dead)
                            float speed = primarySavedVelocityForFix.Length();
                            Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, vFix.Handle, speed);
                            vFix.Velocity = primarySavedVelocityForFix;
                        }
                    }
                    primaryTeleportedVehicle = null;
                }
            }

            // Secondary Vehicle Hard Sync Physics Fix
            if (angleFixFrames > 0)
            {
                angleFixFrames--;
                Vehicle vFix = lastTeleportedVehicle;
                
                if (vFix != null && vFix.Exists())
                {
                    vFix.Position = savedPositionForFix;
                    vFix.Rotation = savedRotationForFix;
                    vFix.SteeringAngle = savedSteeringAngleForFix;

                    if (fixIsStatic)
                    {
                        vFix.IsPositionFrozen = true;
                        vFix.Velocity = Vector3.Zero;
                        vFix.RotationVelocity = Vector3.Zero;
                        Function.Call(Hash.SET_ENTITY_VELOCITY, vFix, 0f, 0f, 0f);
                    }
                    else
                    {
                        vFix.Velocity = savedVelocityForFix;
                        vFix.RotationVelocity = Vector3.Zero;
                    }
                }

                // Finalize secondary vehicle on last frame
                if (angleFixFrames == 0)
                {
                    if (vFix != null && vFix.Exists())
                    {
                        if (fixIsStatic)
                        {
                            vFix.IsPositionFrozen = false;
                        }
                        else
                        {
                            // Re-engage drivetrain after direct velocity sets
                            float speed = savedVelocityForFix.Length();
                            Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, vFix.Handle, speed);
                            vFix.Velocity = savedVelocityForFix;
                        }
                    }
                    lastTeleportedVehicle = null;
                }
            }
        }
    }
}
