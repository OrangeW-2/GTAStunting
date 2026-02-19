using System;
using System.Collections.Generic;

namespace GTAStunting
{
    /// <summary>
    /// Serializable vehicle configuration data for save/load operations.
    /// </summary>
    [Serializable]
    public class VehicleData
    {
        public string Name;
        public int ModelHash;
        public int PrimaryColor;
        public int SecondaryColor;
        public int PearlescentColor;
        public int RimColor;
        public int DashboardColor;
        public int TrimColor;
        public int WindowTint;
        public int Livery;
        public int WheelType;
        public string PlateText;
        public int PlateStyle;
        public List<ModItem> Mods = new List<ModItem>();
        public List<ToggleItem> Toggles = new List<ToggleItem>();
        public List<int> Extras = new List<int>();
        public int Alpha = 255;
        
        // Damage State
        public float EngineHealth = 1000f;
        public float BodyHealth = 1000f;
        public float PetrolTankHealth = 1000f;
        public List<bool> TiresBurst = new List<bool>();
        public List<SerializableVector3> DeformationSamples = new List<SerializableVector3>();
    }

    [Serializable]
    public class SerializableVector3
    {
        public float X;
        public float Y;
        public float Z;

        public SerializableVector3() { }
        public SerializableVector3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}
