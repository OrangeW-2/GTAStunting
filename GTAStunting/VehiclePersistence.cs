using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using GTA;
using GTA.Math;
using GTA.Native;

namespace GTAStunting
{
    /// <summary>
    /// Handles saving and loading vehicle configurations (colors, mods, extras) to/from XML files.
    /// </summary>
    public static class VehiclePersistence
    {
        private static string ConfigFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VehicleConfigs");

        static VehiclePersistence()
        {
            if (!Directory.Exists(ConfigFolder))
                Directory.CreateDirectory(ConfigFolder);
        }

        /// <summary>
        /// Saves the vehicle's configuration to an XML file.
        /// </summary>
        public static void SaveVehicle(Vehicle veh, string filename)
        {
            if (veh == null || !veh.Exists())
            {
                GTAS.Notify("No vehicle to save!");
                return;
            }

            VehicleData data = new VehicleData
            {
                Name = veh.LocalizedName,
                ModelHash = veh.Model.Hash,
                PrimaryColor = (int)veh.Mods.PrimaryColor,
                SecondaryColor = (int)veh.Mods.SecondaryColor,
                PearlescentColor = (int)veh.Mods.PearlescentColor,
                RimColor = (int)veh.Mods.RimColor,
                DashboardColor = (int)veh.Mods.DashboardColor,
                TrimColor = (int)veh.Mods.TrimColor,
                WindowTint = (int)veh.Mods.WindowTint,
                WheelType = (int)veh.Mods.WheelType,
                Livery = veh.Mods.Livery,
                PlateText = veh.Mods.LicensePlate,
                PlateStyle = (int)veh.Mods.LicensePlateStyle,
                Alpha = veh.Opacity
            };

            veh.Mods.InstallModKit();
            foreach (object obj in Enum.GetValues(typeof(VehicleModType)))
            {
                VehicleModType modType = (VehicleModType)obj;
                if (veh.Mods[modType].Count > 0)
                {
                    int index = veh.Mods[modType].Index;
                    if (index >= 0)
                    {
                        data.Mods.Add(new ModItem { ModType = (int)modType, Index = index });
                    }
                }
            }

            foreach (object obj in Enum.GetValues(typeof(VehicleToggleModType)))
            {
                VehicleToggleModType modType = (VehicleToggleModType)obj;
                if (veh.Mods[modType].IsInstalled)
                {
                    data.Toggles.Add(new ToggleItem { ModType = (int)modType, IsActive = true });
                }
            }

            for (int i = 0; i < 15; i++)
            {
                if (veh.IsExtraOn(i))
                    data.Extras.Add(i);
            }

            try
            {
                string path = Path.Combine(ConfigFolder, filename + ".xml");

                if (File.Exists(path))
                {
                    GTAS.Notify("Config already exists: " + filename + " - use different name!");
                    return;
                }

                XmlSerializer serializer = new XmlSerializer(typeof(VehicleData));
                using (StreamWriter writer = new StreamWriter(path))
                {
                    serializer.Serialize(writer, data);
                }
                GTAS.Notify("Vehicle config saved: " + filename);
            }
            catch (Exception ex)
            {
                GTAS.Notify("Save failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Loads a vehicle configuration from an XML file and applies it.
        /// </summary>
        public static void LoadVehicle(Vehicle veh, string filename)
        {
            if (veh == null || !veh.Exists()) return;

            string path = Path.Combine(ConfigFolder, filename + ".xml");
            if (!File.Exists(path))
            {
                GTAS.Notify("Config not found: " + filename);
                return;
            }

            try
            {
                XmlSerializer serializer = new XmlSerializer(typeof(VehicleData));
                VehicleData data;
                using (StreamReader reader = new StreamReader(path))
                {
                    data = (VehicleData)serializer.Deserialize(reader);
                }

                if (veh.Model.Hash != data.ModelHash)
                    GTAS.Notify($"Applying {data.Name} config to {veh.LocalizedName}");

                veh.Mods.InstallModKit();
                veh.Mods.WheelType = (VehicleWheelType)data.WheelType;
                veh.Mods.PrimaryColor = (VehicleColor)data.PrimaryColor;
                veh.Mods.SecondaryColor = (VehicleColor)data.SecondaryColor;
                veh.Mods.PearlescentColor = (VehicleColor)data.PearlescentColor;
                veh.Mods.RimColor = (VehicleColor)data.RimColor;
                veh.Mods.DashboardColor = (VehicleColor)data.DashboardColor;
                veh.Mods.TrimColor = (VehicleColor)data.TrimColor;
                veh.Mods.WindowTint = (VehicleWindowTint)data.WindowTint;
                veh.Mods.Livery = data.Livery;
                veh.Mods.LicensePlate = data.PlateText;
                veh.Mods.LicensePlateStyle = (LicensePlateStyle)data.PlateStyle;

                // Reset all mod slots to stock before applying saved mods.
                // Without this, vehicles with default mods (e.g., Phariah spoiler)
                // would keep those mods if they weren't in the saved config.
                foreach (object obj in Enum.GetValues(typeof(VehicleModType)))
                {
                    VehicleModType modType = (VehicleModType)obj;
                    if (veh.Mods[modType].Count > 0)
                    {
                        veh.Mods[modType].Index = -1;
                    }
                }

                foreach (ModItem mod in data.Mods)
                {
                    VehicleModType modType = (VehicleModType)mod.ModType;
                    if (veh.Mods[modType].Count > 0)
                    {
                        int index = Math.Min(mod.Index, veh.Mods[modType].Count - 1);
                        veh.Mods[modType].Index = index;
                    }
                }

                foreach (ToggleItem toggle in data.Toggles)
                {
                    VehicleToggleModType modType = (VehicleToggleModType)toggle.ModType;
                    veh.Mods[modType].IsInstalled = toggle.IsActive;
                }

                for (int i = 0; i < 15; i++)
                {
                    if (veh.ExtraExists(i))
                        veh.ToggleExtra(i, false);
                }
                foreach (int extra in data.Extras)
                {
                    if (veh.ExtraExists(extra))
                        veh.ToggleExtra(extra, true);
                }

                if (data.Alpha < 255)
                    veh.Opacity = data.Alpha;
                else
                    Function.Call(Hash.RESET_ENTITY_ALPHA, veh.Handle);

                GTAS.Notify("Vehicle loaded!");
            }
            catch (Exception ex)
            {
                GTAS.Notify("Load failed: " + ex.Message);
            }
        }

    }
}
