using GTA;
using GTA.Math;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Taxi boost (hop) functionality with tire smoke effects.
    /// </summary>
    internal static class TaxiBoost
    {
        #region State

        public static bool boosting;

        #endregion

        #region Public Methods

        /// <summary>
        /// Initiates a hop/jump if conditions are met using wheel raycast detection.
        /// </summary>
        public static void Boost()
        {
            if (boosting || Game.IsControlPressed(Control.VehicleRadioWheel) || Game.IsControlPressed(Control.CharacterWheel)) return;
            
            Vehicle vehicle = Game.Player.Character.CurrentVehicle;
            if (vehicle == null || !vehicle.Exists()) return;
            
            if (vehicle.Speed > 5 && !vehicle.IsInAir)
            {
                int idx = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, vehicle, "wheel_lf");
                Vector3 WheelPos = Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, vehicle, idx);
                RaycastResult hit = World.Raycast(WheelPos, (WheelPos + (-vehicle.UpVector * 0.4f)), IntersectFlags.Map, vehicle);

                if (hit.DidHit)
                {
                    vehicle.Velocity += Vector3.WorldUp * 6f;
                    boosting = true;
                    
                    // Spawn smoke puff under each tire
                    SpawnTireSmoke(vehicle);
                }
            }
        }

        /// <summary>
        /// Spawns a puff of smoke under each tire of the vehicle.
        /// </summary>
        private static void SpawnTireSmoke(Vehicle vehicle)
        {
            string[] wheelBones = { "wheel_lf", "wheel_rf", "wheel_lr", "wheel_rr" };
            
            foreach (string boneName in wheelBones)
            {
                int boneIdx = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, vehicle, boneName);
                if (boneIdx != -1)
                {
                    Vector3 wheelPos = Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, vehicle, boneIdx);
                    
                    Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, "core");
                    Function.Call(Hash.USE_PARTICLE_FX_ASSET, "core");
                    
                    Function.Call<int>(Hash.START_PARTICLE_FX_NON_LOOPED_AT_COORD,
                        "exp_grd_bzgas_smoke",
                        wheelPos.X,
                        wheelPos.Y,
                        wheelPos.Z - 0.1f,
                        0f, 0f, 0f,
                        0.5f,
                        false, false, false);
                }
            }
        }

        /// <summary>
        /// Stops the boost state.
        /// </summary>
        public static void StopBoost()
        {
            boosting = false;
        }
        #endregion
    }
}
