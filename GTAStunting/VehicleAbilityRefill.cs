using System;
using System.Diagnostics;
using GTA;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Refills a vehicle's rocket boost, nitro and jump so a stunt can be retried without waiting for the recharge.
    /// </summary>
    internal static class VehicleAbilityRefill
    {
        private const float FULL_ROCKET_BOOST = 1f;

        private const Hash FULLY_CHARGE_NITROUS = (Hash)0x1A2BCC8C636F9226;
        private const int FIRST_LEGACY_BUILD_WITH_NITROUS_CHARGE = 3095;
        private static readonly bool canChargeNitrous = CanChargeNitrous();

        // No native refills the jump, so its charge is written directly. The offset is undocumented
        // and could move in a game update, so only a value that looks like a partial charge is overwritten.
        private const int JUMP_CHARGE_OFFSET = 0x3A0;
        private const float FULL_JUMP_CHARGE = 5f;
        private const float MIN_PARTIAL_JUMP_CHARGE = 0.0001f;

        // How long to wait for an empty jump to start recharging after a load.
        private const int JUMP_REFILL_WAIT_FRAMES = 120;

        // Covers the frames before the load key press reaches the game's controls.
        private const int MIN_BLOCK_FRAMES = 10;

        private static Vehicle blockedVehicle;
        private static int blockFrames;
        private static Vehicle pendingJumpVehicle;
        private static int pendingJumpFrames;

        /// <summary>
        /// Refills the vehicle once the boost/jump button is up. The default load key is also
        /// the game's boost and jump key, so refilling earlier would let the load spend it.
        /// </summary>
        public static void Refill(Vehicle vehicle)
        {
            pendingJumpVehicle = null;
            blockedVehicle = vehicle;
            blockFrames = MIN_BLOCK_FRAMES;
            DisableAbilityControls();
        }

        /// <summary>
        /// Must run every frame to finish a refill.
        /// </summary>
        public static void OnTick()
        {
            if (blockedVehicle != null)
            {
                DisableAbilityControls();
                blockFrames--;
                if (blockFrames > 0 || IsHeld(Control.VehicleRocketBoost) || IsHeld(Control.VehicleCarJump)) return;

                Vehicle vehicle = blockedVehicle;
                blockedVehicle = null;
                if (vehicle.Exists()) RefillNow(vehicle);
                return;
            }

            if (pendingJumpVehicle == null) return;

            pendingJumpFrames--;
            if (!pendingJumpVehicle.Exists() || TryRefillJump(pendingJumpVehicle) || pendingJumpFrames <= 0)
            {
                pendingJumpVehicle = null;
            }
        }

        private static void RefillNow(Vehicle vehicle)
        {
            if (vehicle.HasRocketBoost)
            {
                // A boost still burning from the previous attempt would drain the refill.
                vehicle.IsRocketBoostActive = false;
                Function.Call(Hash.SET_ROCKET_BOOST_FILL, vehicle.Handle, FULL_ROCKET_BOOST);
            }

            if (canChargeNitrous)
            {
                Function.Call(FULLY_CHARGE_NITROUS, vehicle.Handle);
            }

            if (vehicle.CanJump && !TryRefillJump(vehicle))
            {
                pendingJumpVehicle = vehicle;
                pendingJumpFrames = JUMP_REFILL_WAIT_FRAMES;
            }
        }

        /// <summary>
        /// Calling a native the game lacks crashes it. Every Enhanced build has this one,
        /// but Enhanced uses lower build numbers than Legacy, so it is checked by name.
        /// </summary>
        private static bool CanChargeNitrous()
        {
            ProcessModule game = Process.GetCurrentProcess().MainModule;
            return game.ModuleName.Equals("GTA5_Enhanced.exe", StringComparison.OrdinalIgnoreCase)
                || game.FileVersionInfo.FileBuildPart >= FIRST_LEGACY_BUILD_WITH_NITROUS_CHARGE;
        }

        private static void DisableAbilityControls()
        {
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.VehicleRocketBoost, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.VehicleCarJump, true);
        }

        private static bool IsHeld(Control control)
        {
            return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)control);
        }

        /// <summary>
        /// Returns false only while the charge is still empty. Zero is too common in memory to
        /// confirm the offset, so the refill waits until the recharge has started.
        /// </summary>
        private static unsafe bool TryRefillJump(Vehicle vehicle)
        {
            IntPtr address = vehicle.MemoryAddress;
            if (address == IntPtr.Zero) return true;

            float* charge = (float*)(address + JUMP_CHARGE_OFFSET);
            if (*charge == 0f) return false;

            if (*charge >= MIN_PARTIAL_JUMP_CHARGE && *charge < FULL_JUMP_CHARGE)
            {
                *charge = FULL_JUMP_CHARGE;
            }

            return true;
        }
    }
}
