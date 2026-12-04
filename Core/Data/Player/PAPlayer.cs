using System.Collections.Generic;
using System.Linq;

using UnityEngine;

using XInputDotNetPure;
using InControl;
using SteamworksFacepunch;

using BetterLegacy.Configs;
using BetterLegacy.Core.Components.Player;
using BetterLegacy.Core.Data.Beatmap;
using BetterLegacy.Core.Data.Modifiers;
using BetterLegacy.Core.Data.Network;
using BetterLegacy.Core.Managers;
using BetterLegacy.Core.Runtime;
using BetterLegacy.Core.Runtime.Objects;
using BetterLegacy.Menus.UI.Interfaces;

namespace BetterLegacy.Core.Data.Player
{
    /// <summary>
    /// Represents a player in a Project Arrhythmia level.
    /// </summary>
    public class PAPlayer : Exists, IPacket, IModifierReference, ICustomActivatable
    {
        #region Constructors

        public PAPlayer()
        {
            active = true;
            IsLocalPlayer = false;
        }

        public PAPlayer(int index, InputDevice device)
        {
            active = true;
            this.index = index;
            this.device = device;

            playerIndex = GetPlayerIndex(index);

            if (device != null)
            {
                deviceName = device.Name;
                controllerConnected = true;
                sortOrder = device.SortOrder;
            }
            else
                deviceName = "keyboard";

            deviceType = GetDeviceType(deviceName);
            deviceModel = GetDeviceModel(deviceName);
            InputManager.OnDeviceAttached += ControllerConnected;
            InputManager.OnDeviceDetached += ControllerDisconnected;
            SetupInput();
            IsLocalPlayer = true;
            if (RTSteamManager.inst && RTSteamManager.inst.Initialized)
                ID = RTSteamManager.inst.steamUser.steamID;
            var settings = GetPlayerSettings();
            if (settings)
            {
                if (!string.IsNullOrEmpty(settings.displayName))
                    DisplayName = settings.displayName;
                colorSlot = settings.colorSlot;
            }
            Debug.Log($"{InputDataManager.className}Created new Custom Player [{this.index}]");
        }

        public PAPlayer(int index, SteamId id)
        {
            active = true;
            this.index = index;
            ID = id;
            IsLocalPlayer = false;
        }

        #endregion

        #region Values

        /// <summary>
        /// The main player.
        /// </summary>
        public static PAPlayer Main => PlayerManager.inst.players[0];

        /// <summary>
        /// Identification string.
        /// </summary>
        public string id = PAObjectBase.GetStringID();

        /// <summary>
        /// If the player has been spawned.
        /// </summary>
        public bool active;

        /// <summary>
        /// The current lives count of the player.
        /// </summary>
        public int lives = -1;
        /// <summary>
        /// If the player is out of lives.
        /// </summary>
        public bool OutOfLives => lives == 0;

        /// <summary>
        /// Health the player has.
        /// </summary>
        public int health = DEFAULT_MAX_HEALTH;

        /// <summary>
        /// The maximum amount of health the players have.
        /// </summary>
        public static int MaxHealth { get; set; } = DEFAULT_MAX_HEALTH;

        /// <summary>
        /// Health the player has. If it reaches 0, the player dies.
        /// </summary>
        public int Health
        {
            get => Mathf.Clamp(health, 0, MaxHealth);
            set
            {
                health = Mathf.Clamp(value, 0, MaxHealth);
                if (RuntimePlayer && RuntimePlayer.rb)
                    RuntimePlayer.UpdateTail(health, RuntimePlayer.rb.position);
            }
        }

        /// <summary>
        /// Index of the player in <see cref="PlayerManager.players"/>.
        /// </summary>
        public int index;

        /// <summary>
        /// Index of the player in <see cref="PlayerManager.localPlayers"/>.
        /// </summary>
        public int localIndex;

        /// <summary>
        /// Custom color slot for the player. If the value is not in the range of the color list, then use <see cref="index"/>.
        /// </summary>
        public int colorSlot = -1;

        /// <summary>
        /// Custom color slot for the player. If the value is not in the range of the color list, then use <see cref="index"/>.
        /// </summary>
        public int ColorSlot
        {
            get => colorSlot;
            set
            {
                colorSlot = value;
                if (RuntimePlayer)
                    RuntimePlayer.colorSlot = value;
            }
        }

        /// <summary>
        /// Controller device name.
        /// </summary>
        public string deviceName;

        /// <summary>
        /// Controller device type.
        /// </summary>
        public ControllerType deviceType;

        /// <summary>
        /// Controller device model.
        /// </summary>
        public string deviceModel;

        /// <summary>
        /// Player controller reference.
        /// </summary>
        public InputDevice device;

        /// <summary>
        /// <see cref="InputDevice.SortOrder"/> cache.
        /// </summary>
        public int sortOrder;

        /// <summary>
        /// If the players' controller is connected.
        /// </summary>
        public bool controllerConnected;

        /// <summary>
        /// Index of the player according to <see cref="PlayerIndex"/>.
        /// </summary>
        public PlayerIndex playerIndex;

        /// <summary>
        /// Amount the controller is rumbling.
        /// </summary>
        public Vector2 rumble;

        /// <summary>
        /// If the player is currently alive.
        /// </summary>
        public bool Alive => RuntimePlayer;

        /// <summary>
        /// The custom active state.
        /// </summary>
        public bool CustomActive { get; set; } = true;

        /// <summary>
        /// The runtime player reference.
        /// </summary>
        public RTPlayer RuntimePlayer { get; set; }

        /// <summary>
        /// The current player model ID.
        /// </summary>
        public string ModelID => Model.ID;

        /// <summary>
        /// The current player model cache.
        /// </summary>
        public PlayerModel Model { get; set; } = PlayerModel.DefaultPlayer;

        /// <summary>
        /// Player device input.
        /// </summary>
        public PlayerInput Input { get; set; }

        /// <summary>
        /// If the player is a local player.
        /// </summary>
        public bool IsLocalPlayer { get; set; }

        /// <summary>
        /// Steam ID of the player.
        /// </summary>
        public SteamId? ID { get; set; }

        /// <summary>
        /// Name to display for the player.
        /// </summary>
        public string DisplayName { get; set; } = CoreConfig.Instance.DisplayName.Value;

        public RTLevelBase ParentRuntime { get; set; }

        public ModifierReferenceType ReferenceType => ModifierReferenceType.PAPlayer;

        public int IntVariable { get; set; }

        public const int DEFAULT_MAX_HEALTH = 3;

        #endregion

        #region Functions

        public void ReadPacket(NetworkReader reader)
        {
            id = reader.ReadString();
            active = reader.ReadBoolean();
            lives = reader.ReadInt32();
            Health = reader.ReadInt32();
            index = reader.ReadInt32();
            colorSlot = reader.ReadInt32();
            var hasSteamID = reader.ReadBoolean();
            if (hasSteamID)
                ID = reader.ReadUInt64();
            Model = Packet.CreateFromPacket<PlayerModel>(reader);
            DisplayName = reader.ReadString();
        }

        public void WritePacket(NetworkWriter writer)
        {
            writer.Write(id);
            writer.Write(active);
            writer.Write(lives);
            writer.Write(Health);
            writer.Write(index);
            writer.Write(colorSlot);
            if (ID.TryGetValue(out SteamId steamID))
            {
                writer.Write(true);
                writer.Write(steamID);
            }
            else
                writer.Write(false);
            Model.WritePacket(writer);
            writer.Write(DisplayName);
        }

        public void SetCustomActive(bool active)
        {
            CustomActive = active;
            RuntimePlayer?.SetActive(active);
        }

        /// <summary>
        /// Sets the player's model and updates it.
        /// </summary>
        /// <param name="playerModel">Player model to set.</param>
        public void SetModel(PlayerModel playerModel)
        {
            if (ProjectArrhythmia.State.IsOnlineMultiplayer && IsLocalPlayer)
                NetworkManager.inst.RunFunction(NetworkFunction.Group.Player, NetworkFunction.SET_PLAYER_MODEL,
                    new NetworkFunction.ULongParameter(RTSteamManager.inst?.steamUser?.steamID ?? 0),
                    new NetworkFunction.StringParameter(id),
                    playerModel);

            Model = playerModel;
            if (!RuntimePlayer)
                return;
            RuntimePlayer.Model = playerModel;
            RuntimePlayer.UpdateModel();
        }

        /// <summary>
        /// Updates player model data.
        /// </summary>
        public void UpdateModel() => RuntimePlayer?.UpdateModel();

        /// <summary>
        /// Gets the players' maximum amount of health.
        /// </summary>
        /// <returns>Returns the challenge mode default health if the challenge mode default health is greater than 0, otherwise returns the players' local health.</returns>
        public int GetMaxHealth() => RTBeatmap.Current.challengeMode.DefaultHealth > 0 ? RTBeatmap.Current.challengeMode.DefaultHealth : GetProperties()?.Health ?? DEFAULT_MAX_HEALTH;

        /// <summary>
        /// Gets the players' maximum amount of lives.
        /// </summary>
        /// <returns>Returns the challenge mode lives count if the challenge mode lives count is greater than 0, otherwise returns the player controls' lives count.</returns>
        public int GetMaxLives() => RTBeatmap.Current.challengeMode.Lives > 0 ? RTBeatmap.Current.challengeMode.Lives : GetProperties()?.lives ?? -1;

        /// <summary>
        /// Gets the players' properties.
        /// </summary>
        /// <returns>Returns the player model converted to player properties if <see cref="LevelData.allowPlayerModelControls"/> is true, otherwise returns <see cref="GetCustomProperties"/>.</returns>
        public PlayerProperties GetProperties() => GameData.Current.data.level.allowPlayerModelControls ? Model.ToPlayerControl() : GetCustomProperties();

        /// <summary>
        /// Gets the player properties.
        /// </summary>
        /// <returns>Returns the player properties associated with this player.</returns>
        public PlayerProperties GetCustomProperties() => PlayersData.Current && PlayersData.Current.playersProperties.TryGetAt(index, out PlayerProperties playerProperties) ? playerProperties : new PlayerProperties();

        /// <summary>
        /// Gets the player settings.
        /// </summary>
        /// <returns>Returns the player settings associated with this player.</returns>
        public PlayerSettings GetPlayerSettings() => IsLocalPlayer ? PlayerManager.inst.GetPlayerSettings(localIndex) : null;

        /// <summary>
        /// Gets the player variables.
        /// </summary>
        /// <returns>Returns the player variables associated with this player.</returns>
        public Dictionary<string, string> GetPlayerVariables() => PlayerManager.inst.playerVariables.TryGetValue(index, out var variables) ? variables : null;

        /// <summary>
        /// Sets a player variable.
        /// </summary>
        /// <param name="name">Name of the variable.</param>
        /// <param name="value">Value of the variable.</param>
        public void SetVariable(string name, string value)
        {
            if (string.IsNullOrEmpty(name) || value == null)
                return;
            var variables = GetPlayerVariables();
            if (variables == null)
                return;
            variables[name] = value;
            PlayerManager.inst.SavePlayerVariables();
        }

        /// <summary>
        /// Removes a player variable.
        /// </summary>
        /// <param name="name">Name of the variable.</param>
        public void RemoveVariable(string name)
        {
            if (string.IsNullOrEmpty(name))
                return;
            var variables = GetPlayerVariables();
            if (variables == null)
                return;
            variables.Remove(name);
            PlayerManager.inst.SavePlayerVariables();
        }

        /// <summary>
        /// Clears the player variables.
        /// </summary>
        public void ClearVariables()
        {
            var variables = GetPlayerVariables();
            if (variables == null)
                return;
            variables.Clear();
            PlayerManager.inst.SavePlayerVariables();
        }

        /// <summary>
        /// Gets the <see cref="PlayerIndex"/> value for the player.
        /// </summary>
        /// <param name="index">Index of the player controller.</param>
        /// <returns>Returns the <paramref name="index"/> casted to <see cref="PlayerIndex"/>. This is done so more than 4 players is possible.</returns>
        public PlayerIndex GetPlayerIndex(int index) => (PlayerIndex)index;

        /// <summary>
        /// Gets the <see cref="ControllerType"/> of the players' controller.
        /// </summary>
        /// <param name="deviceName">Device name.</param>
        /// <returns>Returns the controller type of the device.</returns>
        public ControllerType GetDeviceType(string deviceName)
        {
            deviceName = deviceName.ToLower().Remove(" ");
            if (deviceName.Contains("xinput") || deviceName.Contains("xbox") || deviceName.Contains("microsoft"))
                return ControllerType.XBox;
            else if (deviceName.Contains("playstation") || deviceName.Contains("ps") || deviceName.Contains("sony"))
                return ControllerType.PS;
            if (string.IsNullOrEmpty(deviceName) || deviceName.Contains("keyboard"))
                return ControllerType.Keyboard;
            return ControllerType.Unknown;
        }

        /// <summary>
        /// Gets the device model of the players' controller.
        /// </summary>
        /// <param name="deviceName">Device name.</param>
        /// <returns>Returns the device model name of the device.</returns>
        public string GetDeviceModel(string deviceName) => GetDeviceType(deviceName) switch
        {
            ControllerType.XBox => "XBox Controller",
            ControllerType.PS => "PlayStation Controller",
            ControllerType.Keyboard => "Keyboard",
            _ => "Unknown Controller",
        };

        /// <summary>
        /// Function for <see cref="InputManager.OnDeviceDetached"/>
        /// </summary>
        /// <param name="device">The device that was disconnected.</param>
        public void ControllerDisconnected(InputDevice device)
        {
            if (device.SortOrder != sortOrder || GetDeviceModel(device.Name) != deviceModel)
                return;

            if (InputSelectInterface.Current)
            {
                InputManager.OnDeviceAttached -= ControllerConnected;
                InputManager.OnDeviceDetached -= ControllerDisconnected;
                PlayerManager.inst.players.RemoveAt(index);
                for (int i = 0; i < PlayerManager.inst.players.Count; i++)
                {
                    PlayerManager.inst.players[i].index = i;
                    PlayerManager.inst.players[i].playerIndex = GetPlayerIndex(i);
                }
            }

            controllerConnected = false;
            this.device = null;
            Input = null;

            InputDataManager.inst.SetAllControllerRumble(0f);
            ControllerDisconnectedInterface.Init(index);
            Debug.LogFormat("{0}Disconnected Controler was attached to player. Controller [{1}] [{2}] -/- Player [{3}]", InputDataManager.className, device.Name, device.SortOrder, index);
        }

        /// <summary>
        /// Function for <see cref="InputManager.OnDeviceAttached"/>
        /// </summary>
        /// <param name="device">The device that was connected.</param>
        public void ControllerConnected(InputDevice device)
        {
            if (device.SortOrder != sortOrder || GetDeviceModel(device.Name) != deviceModel)
                return;

            InputDataManager.inst.ThereIsNoPlayerUsingJoystick(device);
            controllerConnected = true;
            this.device = device;

            var input = PlayerInput.Controller;
            input.Device = device;
            Input = input;

            ControllerDisconnectedInterface.Current?.Reconnected();
            Debug.LogFormat("{0}Connected Controller exists in players. Controller [{1}] [{2}] -> Player [{3}]", InputDataManager.className, device.Name, device.SortOrder, index);
        }

        /// <summary>
        /// Resets the players' health to the current default.
        /// </summary>
        public void ResetHealth()
        {
            Health = GetDefaultHealth();
            if (IsLocalPlayer && ProjectArrhythmia.State.IsInLobby)
                NetworkManager.inst.RunFunction(NetworkFunction.Group.Player, NetworkFunction.PLAYER_RESET_HEALTH,
                    new NetworkFunction.ULongParameter(RTSteamManager.inst?.steamUser?.steamID ?? 0),
                    new NetworkFunction.StringParameter(id));
        }

        /// <summary>
        /// Gets the default health for this player.
        /// </summary>
        /// <returns>Returns the challenge mode default health if the user is not editing and the challenge mode default health is greater than 0, otherwise returns the players' local health.</returns>
        public int GetDefaultHealth() => !ProjectArrhythmia.State.IsEditing && RTBeatmap.Current.challengeMode.DefaultHealth > 0 ? RTBeatmap.Current.challengeMode.DefaultHealth : GetProperties()?.Health ?? DEFAULT_MAX_HEALTH;

        /// <summary>
        /// Initializes the player input.
        /// </summary>
        public void SetupInput()
        {
            if (device == null)
            {
                Input = (ProjectArrhythmia.State.InEditor || PlayerConfig.Instance.AllowControllerIfSinglePlayer.Value) && (PlayerManager.inst.IsSingleplayer || PlayerManager.inst.players.Count(x => x.IsLocalPlayer) == 1) ?
                    PlayerInput.ControllerAndKeyboard :
                    PlayerInput.Keyboard;
                return;
            }

            var input = PlayerInput.Controller;
            input.Device = device;
            Input = input;
        }

        public IRTObject GetRuntimeObject() => RuntimePlayer;

        public IPrefabable AsPrefabable() => null;
        public ITransformable AsTransformable() => RuntimePlayer;

        public ModifierLoop GetModifierLoop() => RuntimePlayer?.controlLoop;

        #endregion
    }
}
