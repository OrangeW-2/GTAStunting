using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using System.IO;
using GTA.UI;

namespace GTAStunting
{
    /// <summary>
    /// Main script for GTA Stunting mod. Handles input, settings, and coordinates all subsystems.
    /// </summary>
    public class GTAS : Script
    {
        #region Fields

        // State
        private static bool time_frozen;
        private static bool ghost_town;
        private static int invulnerableState; // 0 = off, 1 = player only, 2 = player + vehicle
        private static bool unnoticable;
        private static bool wasRecording = false;
        private static bool showActionReplayWarning = false;
        private static bool enableActionReplayWarning = true;
        public static bool AutoActionReplay = false;
        private static HashSet<int> boostVehicleHashes;

        // Feature Enable States (loaded from [Features] section)
        public static bool TaxiBoostEnabled = false;
        public static bool LinearSteeringEnabled = false;
        public static bool GhostPlaybackEnabled = false;
        public static bool SpeedGraphEnabled = true;
        public static bool SpeedTrackerEnabled = true;
        public static bool AttemptScrobblerEnabled = true;
        public static bool JetpackEnabled = true;
        public static bool TeleporterEnabled = true;
        public static bool VehicleSpawnerEnabled = true;
        public static bool VehiclePersistenceEnabled = true;

        // Keyboard Controls
        private Keys key_save;
        private GTA.Control control_save;
        private GTA.Control key_save_modifier;
        private Keys key_load;
        private GTA.Control control_load;
        private GTA.Control key_load_modifier;
        private Keys key_save_momentum;
        private Keys key_load_momentum;
        private Keys key_spawn;
        private Keys key_jetpack;
        private Keys key_jetpack_forward;
        private Keys key_jetpack_backward;
        private Keys key_jetpack_up;
        private Keys key_jetpack_down;
        private Keys key_noticable;
        private Keys key_vulnerable;
        private Keys key_time;
        private Keys key_ghosttown;
        private Keys key_weather;
        private Keys key_save_second_vehicle;
        private Keys key_save_second_position;
        private Keys key_export_data;
        private Keys key_clear_attempts;
        private Keys key_show_stats;
        private Keys key_toggle_graph;
        private Keys key_save_ghost;
        private Keys key_import_ghosts;
        private Keys key_save_vehicle_config;
        private Keys key_load_vehicle_config;
        private Keys key_linear_steering;
        private Keys key_ghost_record;
        private Keys key_scrobble_toggle;
        private Keys key_scrobble_save;
        private Keys key_scrobble_load;
        private Keys key_marker;

        // Controller Bindings
        private GTA.Control controllerSave;
        private GTA.Control controllerLoad;
        private GTA.Control controllerSaveModifier;
        private GTA.Control controllerLoadModifier;
        private const GTA.Control ControlNone = (GTA.Control)(-1);

        private HashSet<GTA.Control> currentFrameInputs = new HashSet<GTA.Control>();
        private HashSet<GTA.Control> previousFrameInputs = new HashSet<GTA.Control>();
        private const float CONTROL_PRESSED_THRESHOLD = 0.5f;

        #endregion

        #region Constructor

        public GTAS()
        {
            boostVehicleHashes = new HashSet<int>
            {
                Function.Call<int>(Hash.GET_HASH_KEY, "taxi"),
                Function.Call<int>(Hash.GET_HASH_KEY, "dynasty"),
                Function.Call<int>(Hash.GET_HASH_KEY, "eudora"),
                Function.Call<int>(Hash.GET_HASH_KEY, "broadway")
            };

            Tick += OnTick;
            Aborted += OnAborted;
            KeyDown += OnKeyDown;
            KeyUp += OnKeyUp;

            EnsureSettings();
            string iniPath = Path.ChangeExtension(Filename, ".ini");
            LoadSettings(ScriptSettings.Load(iniPath));

            Function.Call(Hash.DISABLE_STUNT_JUMP_SET, 0);
        }

        #endregion

        #region Event Handlers

        private void OnTick(object sender, EventArgs e)
        {
            Player player = Game.Player;
            Ped ped = player?.Character;
            if (ped == null || !ped.Exists()) return;

            SpeedTracker.RecordTick();
            SpeedGraph.Update();
            SpeedGraph.Draw();
            SteeringManager.Update();
            GhostRecorder.Update();
            AttemptScrobbler.Update();
            AttemptScrobbler.Draw();
            WorldMarker.Draw();
            NotificationManager.DrawNotifications();

            bool isRecording = Function.Call<bool>((Hash)0x1897CA71995A90B4); // IS_REPLAY_RECORDING
            
            if (isRecording)
            {
                showActionReplayWarning = false;
            }
            else if (wasRecording && !isRecording)
            {
                showActionReplayWarning = true;
            }
            
            wasRecording = isRecording;

            if (enableActionReplayWarning && showActionReplayWarning)
            {
                DrawText("~r~Action Replay stopped! Press F2 to restart.", 0.5f, 0.05f, 0.5f, 255, 0, 0);
            }

            Teleporter.OnTick();
            UpdateInputState();

            if (control_save != ControlNone && IsInputJustActive(control_save) && IsModifierMet(key_save_modifier))
            {
                Entity entity = GetControlledEntity();
                if (entity != null) Teleporter.Save(entity);
            }
            if (control_load != ControlNone && IsInputJustActive(control_load) && IsModifierMet(key_load_modifier))
            {
                Teleporter.Load(ped);
            }

            if (Game.LastInputMethod == InputMethod.GamePad)
            {
                if (controllerSave != control_save)
                {
                    bool saveModMet = (controllerSaveModifier == ControlNone) || IsInputActive(controllerSaveModifier);
                    if (saveModMet && IsInputJustActive(controllerSave))
                    {
                        Entity entity = GetControlledEntity();
                        if (entity != null) Teleporter.Save(entity);
                    }
                }
                
                if (controllerLoad != control_load)
                {
                    bool loadModMet = (controllerLoadModifier == ControlNone) || IsInputActive(controllerLoadModifier);
                    if (loadModMet && IsInputJustActive(controllerLoad))
                    {
                        Teleporter.Load(ped);
                    }
                }
            }

            if (time_frozen && World.NextWeather != World.Weather)
            {
                World.NextWeather = World.Weather;
            }

            if (ghost_town)
            {
                Function.Call(Hash.SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0);
                Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0);
                Function.Call(Hash.SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0);
            }

            if (Jetpack.is_active)
            {
                Vector3 direction = Vector3.Zero;
                Entity controlledEntity = GetControlledEntity();
                if (controlledEntity != null)
                {
                    if (Game.IsKeyPressed(key_jetpack_forward)) direction += controlledEntity.ForwardVector;
                    if (Game.IsKeyPressed(key_jetpack_backward)) direction -= controlledEntity.ForwardVector;
                    if (Game.IsKeyPressed(key_jetpack_up)) direction += Vector3.WorldUp;
                    if (Game.IsKeyPressed(key_jetpack_down)) direction += Vector3.WorldDown;
                    Jetpack.Move(direction);
                }
            }

            if (TaxiBoostEnabled)
            {
                Vehicle currentVehicle = ped.CurrentVehicle;
                if (currentVehicle != null && currentVehicle.Exists() && boostVehicleHashes.Contains(currentVehicle.Model.Hash))
                {
                    if (Game.IsControlEnabled(GTA.Control.VehicleHeadlight))
                        Game.DisableControlThisFrame(GTA.Control.VehicleHeadlight);

                    if (!TaxiBoost.boosting && Game.IsControlJustPressed(GTA.Control.VehicleHeadlight))
                    {
                        TaxiBoost.Boost();
                        return;
                    }

                    if (TaxiBoost.boosting && Game.IsControlJustReleased(GTA.Control.VehicleHeadlight))
                        TaxiBoost.StopBoost();
                }
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e) { }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            Player player = Game.Player;
            Ped ped = player?.Character;
            if (ped == null || !ped.Exists()) return;

            if (TeleporterEnabled)
            {
                if (key_save != Keys.None && e.KeyCode == key_save && IsModifierMet(key_save_modifier))
                {
                    Entity entity = GetControlledEntity();
                    if (entity != null) Teleporter.Save(entity);
                    return;
                }
                if (key_load != Keys.None && e.KeyCode == key_load && IsModifierMet(key_load_modifier)) { Teleporter.Load(ped); return; }
            }
            if (TeleporterEnabled)
            {
                if (e.KeyCode == key_save_momentum)
                {
                    Entity entity = GetControlledEntity();
                    if (entity != null) Teleporter.Save(entity);
                    return;
                }
                if (e.KeyCode == key_load_momentum) { Teleporter.LoadWithSpeed(ped); return; }
                if (e.KeyCode == key_save_second_vehicle) { Teleporter.SaveSecondVehicle(); return; }
                if (e.KeyCode == key_save_second_position) { Teleporter.SaveSecondPosition(); return; }
            }

            if (VehicleSpawnerEnabled && e.KeyCode == key_spawn) { VehicleSpawner.Spawner(""); return; }
            if (JetpackEnabled && e.KeyCode == key_jetpack) { Jetpack.Toggle(); return; }
            if (e.KeyCode == key_noticable) { ToggleNoticable(); return; }
            if (e.KeyCode == key_vulnerable) { ToggleVulnerable(); return; }
            if (e.KeyCode == key_time) { ToggleTimeFreeze(); return; }
            if (e.KeyCode == key_ghosttown) { ToggleGhostTown(); return; }
            if (e.KeyCode == key_weather) { CycleWeather(); return; }

            if (e.KeyCode == key_export_data) { SpeedTracker.ExportToCSV(); return; }
            if (SpeedGraphEnabled && e.KeyCode == key_toggle_graph) { SpeedGraph.Toggle(); return; }
            if (e.KeyCode == key_save_ghost) { SpeedTracker.SaveLastAttempt(); return; }
            if (e.KeyCode == key_import_ghosts)
            {
                string input = Game.GetUserInput("");
                if (!string.IsNullOrEmpty(input)) SpeedTracker.ImportFromCSV(input);
                return;
            }

            if (VehiclePersistenceEnabled)
            {
                if (e.KeyCode == key_save_vehicle_config)
                {
                    Ped character = Game.Player.Character;
                    if (character.IsInVehicle())
                    {
                        string input = Game.GetUserInput("");
                        if (!string.IsNullOrEmpty(input))
                            VehiclePersistence.SaveVehicle(character.CurrentVehicle, input);
                    }
                    else
                    {
                        Notify("Must be in a vehicle!");
                    }
                    return;
                }

                if (e.KeyCode == key_load_vehicle_config)
                {
                    Ped character = Game.Player.Character;
                    if (character.IsInVehicle())
                    {
                        string input = Game.GetUserInput("");
                        if (!string.IsNullOrEmpty(input))
                            VehiclePersistence.LoadVehicle(character.CurrentVehicle, input);
                    }
                    else
                    {
                        Notify("Must be in a vehicle!");
                    }
                    return;
                }
            }

            if (LinearSteeringEnabled && e.KeyCode == key_linear_steering) { SteeringManager.Toggle(); return; }
            if (GhostPlaybackEnabled && e.KeyCode == key_ghost_record) { GhostRecorder.ToggleRecording(); return; }
            if (e.KeyCode == key_marker) { WorldMarker.Toggle(); return; }

            if (AttemptScrobblerEnabled)
            {
                if (e.KeyCode == key_scrobble_save) { ScrobbleCheckpoint.SaveCurrentPosition(); return; }
                if (e.KeyCode == key_scrobble_load) { ScrobbleCheckpoint.LoadSavedCheckpoint(); return; }
                if (e.KeyCode == key_scrobble_toggle) { AttemptScrobbler.Enter(); return; }
            }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            NotificationManager.SetEnabled(false);
            if (time_frozen) ToggleTimeFreeze();
            if (ghost_town) ToggleGhostTown();
            if (unnoticable) ToggleNoticable();
            if (invulnerableState > 0) { invulnerableState = 0; ToggleVulnerable(); invulnerableState = 0; }
            if (Jetpack.is_active) Jetpack.Toggle();

            foreach (Vehicle v in VehicleSpawner.vehicles)
            {
                if (v != null) v.Delete();
            }
        }

        #endregion

        #region Settings

        private void LoadSettings(ScriptSettings settings)
        {
            TaxiBoostEnabled = settings.GetValue("Features", "TaxiBoost", false);
            LinearSteeringEnabled = settings.GetValue("Features", "LinearSteering", false);
            GhostPlaybackEnabled = settings.GetValue("Features", "GhostPlayback", false);
            SpeedGraphEnabled = settings.GetValue("Features", "SpeedGraph", true);
            SpeedTrackerEnabled = settings.GetValue("Features", "SpeedTracker", true);
            AttemptScrobblerEnabled = settings.GetValue("Features", "AttemptScrobbler", true);
            JetpackEnabled = settings.GetValue("Features", "Jetpack", true);
            TeleporterEnabled = settings.GetValue("Features", "Teleporter", true);
            VehicleSpawnerEnabled = settings.GetValue("Features", "VehicleSpawner", true);
            VehiclePersistenceEnabled = settings.GetValue("Features", "VehiclePersistence", true);

            ParseHybrid(settings, "Controls", "Save Position", "Y", out key_save, out control_save);
            ParseHybrid(settings, "Controls", "Load Position", "E", out key_load, out control_load);
            Enum.TryParse(settings.GetValue("Controls", "Save with Speed", "OemCloseBrackets"), out key_save_momentum);
            Enum.TryParse(settings.GetValue("Controls", "Load with Speed", "OemOpenBrackets"), out key_load_momentum);
            Enum.TryParse(settings.GetValue("Controls", "Save Second Vehicle", "N"), out key_save_second_vehicle);
            Enum.TryParse(settings.GetValue("Controls", "Save Second Position", "M"), out key_save_second_position);

            Enum.TryParse(settings.GetValue("Controls", "Spawn Vehicle", "J"), out key_spawn);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Jetpack", "B"), out key_jetpack);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Noticable", "K"), out key_noticable);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Vulnerable", "L"), out key_vulnerable);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Time Freeze", "I"), out key_time);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Ghost Town", "O"), out key_ghosttown);
            Enum.TryParse(settings.GetValue("Controls", "Cycle Weather", "U"), out key_weather);

            Enum.TryParse(settings.GetValue("Controls", "Jetpack Forward", "W"), out key_jetpack_forward);
            Enum.TryParse(settings.GetValue("Controls", "Jetpack Backward", "S"), out key_jetpack_backward);
            Enum.TryParse(settings.GetValue("Controls", "Jetpack Up", "Space"), out key_jetpack_up);
            Enum.TryParse(settings.GetValue("Controls", "Jetpack Down", "C"), out key_jetpack_down);

            Enum.TryParse(settings.GetValue("Controls", "Export Data", "F5"), out key_export_data);
            Enum.TryParse(settings.GetValue("Controls", "Clear Attempts", "F6"), out key_clear_attempts);
            Enum.TryParse(settings.GetValue("Controls", "Show Stats", "F7"), out key_show_stats);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Graph", "G"), out key_toggle_graph);
            Enum.TryParse(settings.GetValue("Controls", "Save Ghost", "F8"), out key_save_ghost);
            Enum.TryParse(settings.GetValue("Controls", "Import Ghosts", "F9"), out key_import_ghosts);

            Enum.TryParse(settings.GetValue("Controls", "Save Vehicle Config", "F10"), out key_save_vehicle_config);
            Enum.TryParse(settings.GetValue("Controls", "Load Vehicle Config", "F11"), out key_load_vehicle_config);

            Enum.TryParse(settings.GetValue("Controls", "Toggle Linear Steering", "F12"), out key_linear_steering);
            Enum.TryParse(settings.GetValue("Controls", "Ghost Record", "T"), out key_ghost_record);

            Enum.TryParse(settings.GetValue("Controls", "Scrobble Toggle", "OemQuestion"), out key_scrobble_toggle);
            Enum.TryParse(settings.GetValue("Controls", "Scrobble Save", "Oemcomma"), out key_scrobble_save);
            Enum.TryParse(settings.GetValue("Controls", "Scrobble Load", "OemPeriod"), out key_scrobble_load);
            Enum.TryParse(settings.GetValue("Controls", "Toggle Marker", "P"), out key_marker);

            GTA.Control ParseControl(string section, string key, string defaultName)
            {
                 string val = settings.GetValue(section, key, defaultName);
                 if (val.Equals("None", StringComparison.OrdinalIgnoreCase)) return ControlNone;
                 if (Enum.TryParse(val, out GTA.Control result)) return result;
                 return ControlNone;
            }

            controllerSave = ParseControl("Controller", "Save", "ScriptPadDown");
            controllerLoad = ParseControl("Controller", "Load", "VehicleHorn");
            controllerSaveModifier = ParseControl("Controller", "SaveModifier", "None");
            controllerLoadModifier = ParseControl("Controller", "LoadModifier", "None");
            key_save_modifier = ParseControl("Controls", "Save Position Modifier", "None");
            key_load_modifier = ParseControl("Controls", "Load Position Modifier", "None");

            void ParseHybrid(ScriptSettings s, string section, string key, string defaultVal, out Keys outKey, out GTA.Control outControl)
            {
                string val = s.GetValue(section, key, defaultVal);
                outKey = Keys.None;
                outControl = ControlNone;
                if (Enum.TryParse(val, true, out Keys k) && k != Keys.None)
                {
                    outKey = k;
                    return;
                }
                if (Enum.TryParse(val, true, out GTA.Control c))
                {
                    outControl = c;
                    return;
                }

                if (Enum.TryParse(defaultVal, true, out Keys defK)) outKey = defK;
                else if (Enum.TryParse(defaultVal, true, out GTA.Control defC)) outControl = defC;
            }

            if (settings.GetValue("Defaults", "Frozen Time", false)) ToggleTimeFreeze();
            if (settings.GetValue("Defaults", "Ghost Town", false)) ToggleGhostTown();
            string invulnSetting = settings.GetValue("Defaults", "Invulnerable", "2");
            if (int.TryParse(invulnSetting, out int invulnLevel))
            {
                invulnerableState = invulnLevel % 3;
            }
            else if (bool.TryParse(invulnSetting, out bool invulnBool) && invulnBool)
            {
                invulnerableState = 2;
            }
            if (invulnerableState > 0)
            {
                bool playerInvuln = invulnerableState >= 1;
                bool vehicleInvuln = invulnerableState == 2;
                Function.Call(Hash.SET_PLAYER_INVINCIBLE_BUT_HAS_REACTIONS, Game.Player, playerInvuln);
            }
            if (settings.GetValue("Defaults", "Unnoticable", false)) ToggleNoticable();

            Weather weather;
            if (Enum.TryParse(settings.GetValue("Defaults", "Weather", ""), out weather))
                World.Weather = weather;

            Function.Call(Hash.SET_CLOCK_TIME, settings.GetValue("Defaults", "Time of day", 12), 0, 0);

            Jetpack.LoadSettings(settings);
            NotificationManager.SetEnabled(settings.GetValue("UI", "Notify", true));
            enableActionReplayWarning = settings.GetValue("UI", "ActionReplayWarning", true);
            AutoActionReplay = settings.GetValue("Defaults", "AutoActionReplay", true);
        }

        #endregion

        #region Utility Methods

        /// <summary>
        /// Shows a notification to the player (if notifications are enabled).
        /// </summary>
        public static void Notify(string message)
        {
            NotificationManager.Show(message);
        }

        /// <summary>
        /// Returns the entity the player is currently controlling (vehicle or ped).
        /// </summary>
        public static Entity GetControlledEntity()
        {
            Player player = Game.Player;
            Ped ped = player?.Character;
            if (ped == null || !ped.Exists()) return null;

            if (ped.IsInVehicle())
            {
                Vehicle vehicle = ped.CurrentVehicle;
                if (vehicle != null && vehicle.Exists())
                    return vehicle;
            }
            return ped;
        }

        /// <summary>
        /// Updates the state of all monitored inputs.
        /// </summary>
        private void UpdateInputState()
        {
            var temp = previousFrameInputs;
            previousFrameInputs = currentFrameInputs;
            currentFrameInputs = temp;
            currentFrameInputs.Clear();

            CheckAndTrackInput(controllerSave);
            CheckAndTrackInput(controllerLoad);
            CheckAndTrackInput(controllerSaveModifier);
            CheckAndTrackInput(controllerLoadModifier);
            CheckAndTrackInput(key_save_modifier);
            CheckAndTrackInput(key_load_modifier);
            CheckAndTrackInput(control_save);
            CheckAndTrackInput(control_load);
        }

        private void CheckAndTrackInput(GTA.Control control)
        {
            if (control == ControlNone) return;
            if (Game.GetDisabledControlValueNormalized(control) >= CONTROL_PRESSED_THRESHOLD)
            {
                currentFrameInputs.Add(control);
            }
        }

        /// <summary>
        /// Returns true if the control is currently held down this frame.
        /// </summary>
        private bool IsInputActive(GTA.Control control)
        {
            return currentFrameInputs.Contains(control);
        }

        /// <summary>
        /// Returns true if the control transitioned from UP to DOWN this frame.
        /// </summary>
        private bool IsInputJustActive(GTA.Control control)
        {
            return currentFrameInputs.Contains(control) && !previousFrameInputs.Contains(control);
        }

        private bool IsModifierMet(GTA.Control modifier)
        {
            if (modifier == ControlNone) return true;
            return Game.GetDisabledControlValueNormalized(modifier) >= CONTROL_PRESSED_THRESHOLD;
        }

        private void EnsureSettings()
        {
            string path = Path.ChangeExtension(Filename, ".ini");
            if (File.Exists(path)) return;

            string defaults = @"[Features]
;Feature toggles - set to false to completely disable a feature
TaxiBoost=false
LinearSteering=false
GhostPlayback=false
SpeedGraph=true
SpeedTracker=true
AttemptScrobbler=true
Jetpack=true
Teleporter=true
VehicleSpawner=true
VehiclePersistence=true

[Controls]
Save Position=Y
Save Position Modifier=None
Load Position=E
Load Position Modifier=None
Save with Speed=OemCloseBrackets
Load with Speed=OemOpenBrackets
Save Second Vehicle=N
Save Second Position=M
Spawn Vehicle=J
Toggle Jetpack=B
Toggle Noticable=K
Toggle Vulnerable=L
Toggle Time Freeze=I
Toggle Ghost Town=O
Cycle Weather=U
Jetpack Forward=W
Jetpack Backward=S
Jetpack Up=Space
Jetpack Down=C
Export Data=F5
Clear Attempts=F6
Show Stats=F7
Toggle Graph=G
Save Ghost=F8
Import Ghosts=F9
Save Vehicle Config=F10
Load Vehicle Config=F11
Toggle Linear Steering=F12
Ghost Record=T
Scrobble Toggle=OemQuestion
Scrobble Save=Oemcomma
Scrobble Load=OemPeriod
Toggle Marker=P

[Controller]
;Teleport save and loading!
;Use 'None' for NO modifier
Save=ScriptPadDown
SaveModifier=None
Load=VehicleHorn
LoadModifier=None

[Defaults]
Frozen Time=True
Ghost Town=True
;Invulnerable: 0=Off, 1=Player Only, 2=Player+Vehicle
Invulnerable=2
Unnoticable=True
Weather=ExtraSunny
Time of day=12
AutoActionReplay=True

[Jetpack]
Speed=10
Speed Multiplier=100
Speed Min=0
Speed Max=5000

[UI]
Notify=true
ActionReplayWarning=true";

            try
            {
                File.WriteAllText(path, defaults);
                Notify("Generated default settings file.");
            }
            catch (Exception ex)
            {
                Notify("Failed to generate settings: " + ex.Message);
            }
        }

        #endregion

        #region Toggle Methods

        public static void DrawText(string text, float x, float y, float scale, int r, int g, int b)
        {
            Function.Call(Hash.SET_TEXT_FONT, 4);
            Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, r, g, b, 255);
            Function.Call(Hash.SET_TEXT_CENTRE, true);
            Function.Call(Hash.SET_TEXT_OUTLINE);
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
        }

        private static void ToggleTimeFreeze()
        {
            time_frozen = !time_frozen;
            Function.Call(Hash.PAUSE_CLOCK, time_frozen);
            Notify(time_frozen ? "Time & Weather Frozen" : "Time & Weather Unfrozen");
        }

        private static void ToggleGhostTown()
        {
            ghost_town = !ghost_town;
            Function.Call(Hash.SET_DISTANT_CARS_ENABLED, !ghost_town);
            Function.Call(Hash.DISABLE_VEHICLE_DISTANTLIGHTS, ghost_town);
            Notify(ghost_town ? "Ghost Town on" : "Ghost Town off");
        }

        private static void CycleWeather()
        {
            World.Weather = World.Weather != Weather.Halloween ? World.Weather + 1 : Weather.ExtraSunny;
            Notify("Weather set to " + World.Weather);
        }

        private static void ToggleVulnerable()
        {
            invulnerableState = (invulnerableState + 1) % 3;
            
            bool playerInvuln = invulnerableState >= 1;
            bool vehicleInvuln = invulnerableState == 2;
            
            Function.Call(Hash.SET_PLAYER_INVINCIBLE_BUT_HAS_REACTIONS, Game.Player, playerInvuln);
            
            Vehicle veh = Game.Player.Character.CurrentVehicle;
            if (veh != null && veh.Exists())
            {
                Function.Call(Hash.SET_ENTITY_PROOFS, veh.Handle, vehicleInvuln, false, vehicleInvuln, vehicleInvuln, false, false, 0, false);
                Function.Call(Hash.SET_VEHICLE_CAN_BE_VISIBLY_DAMAGED, veh.Handle, !vehicleInvuln);
            }
            
            string[] stateNames = { "Vulnerable", "Invulnerable (Player Only)", "Invulnerable (Player + Vehicle)" };
            Notify(stateNames[invulnerableState]);
        }

        private static void ToggleNoticable()
        {
            unnoticable = !unnoticable;
            Function.Call(Hash.SET_EVERYONE_IGNORE_PLAYER, Game.Player, unnoticable);
            Function.Call(Hash.SET_POLICE_IGNORE_PLAYER, Game.Player, unnoticable);
            Function.Call(Hash.SET_DISPATCH_COPS_FOR_PLAYER, Game.Player, !unnoticable);
            Game.MaxWantedLevel = unnoticable ? 0 : 5;
            Notify(unnoticable ? "Unnoticable" : "Noticable");
        }

        #endregion
        #region Debug Helpers

        public static void RestartActionReplay()
        {
            if (!AutoActionReplay) return;

            Function.Call((Hash)0x88BB3507ED41A240); // CANCEL_REPLAY_RECORDING
            Script.Yield();
            
            // START_REPLAY_RECORDING = 0xC3AC2FFF9612AC81 (Mode 0 = Action Replay, like F2)
            Function.Call((Hash)0xC3AC2FFF9612AC81, 0);
        }

        #endregion
    }
}
