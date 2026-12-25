using BepInEx;
using BepInEx.Configuration;
using Photon.Pun;
using Photon.Realtime; 
using System;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

#nullable enable
namespace MonoSandbox.DiscordRPC;

public class DiscordRPC : MonoBehaviour
{
    [BepInDependency("dev.gorillalibrary")]
    [BepInPlugin("com.imcrab.gorillatag.gorillarpc", "GorillaRPC", "1.0.0")]
    // completely yoinked from https://github.com/immcrab/GorillaRPC/tree/main
    // go check out his work its like lwk really good.
    public class GorillaRPC : BaseUnityPlugin, IConnectionCallbacks, IMatchmakingCallbacks, IInRoomCallbacks
    {
        private GorillaRPCClient rpc;
        private bool inRoom;

        private ConfigEntry<bool> showYourLobby;
        private ConfigEntry<bool> showOnlyPublics;

        void Awake()
        {
            showYourLobby = Config.Bind("Settings", "show_your_lobby", false, "");
            showOnlyPublics = Config.Bind("Settings", "show_only_publics", true, "");
        }

        void Start()
        {
            PhotonNetwork.AddCallbackTarget(this);
        }

        void OnEnable()
        {
            HarmonyPatches.ApplyHarmonyPatches();
            rpc = new GorillaRPCClient();
            rpc.Initialize("1449943946489761802");
            UpdateRPC("Launched Gorilla Tag", "Playing Gorilla Tag");
        }

        void OnDisable()
        {
            HarmonyPatches.RemoveHarmonyPatches();
            PhotonNetwork.RemoveCallbackTarget(this);
            rpc?.Dispose();
        }

        void Update()
        {
            rpc?.Update();
        }

        private void UpdateRPC(string details, string state)
        {
            if (rpc == null || !rpc.IsConnected) return;
            rpc.SetPresence(details, state, "gorilla", "Gorilla Tag");
        }

        private string CurrentGamemode()
        {
            if (PhotonNetwork.CurrentRoom == null) return "Menu";

            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out object mode))
            {
                string m = mode.ToString()
                    .Replace("private", "")
                    .Replace("DEFAULT", "")
                    .Replace("_", " ")
                    .Trim();

                return string.IsNullOrEmpty(m) ? "Casual" : char.ToUpper(m[0]) + m.Substring(1);
            }

            return "Casual";
        }

        private bool IsPrivate()
        {
            if (PhotonNetwork.CurrentRoom == null) return false;

            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out object mode))
                return mode.ToString().ToLower().Contains("private");

            return false;
        }

        private string RoomInfo()
        {
            if (PhotonNetwork.CurrentRoom == null) return "Not in a room";

            int p = PhotonNetwork.CurrentRoom.PlayerCount;
            int m = PhotonNetwork.CurrentRoom.MaxPlayers;
            string code = PhotonNetwork.CurrentRoom.Name;

            bool showCode = showYourLobby.Value || (!IsPrivate() && showOnlyPublics.Value);
            string codeText = showCode && !string.IsNullOrEmpty(code) ? $" | Code: {code}" : "";

            return $"Gamemode: {CurrentGamemode()} | {p}/{m} Players{codeText}";
        }

        private string RoomType()
        {
            if (PhotonNetwork.CurrentRoom == null) return "In the menu";
            return IsPrivate() ? "In a private lobby" : "In a public lobby";
        }

        public void OnJoinedRoom()
        {
            inRoom = true;
            UpdateRPC(RoomType(), RoomInfo());
        }

        public void OnLeftRoom()
        {
            inRoom = false;
            UpdateRPC("In menu", "Playing Gorilla Tag");
        }

        public void OnPlayerEnteredRoom(Player newPlayer)
        {
            if (inRoom) UpdateRPC(RoomType(), RoomInfo());
        }

        public void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (inRoom) UpdateRPC(RoomType(), RoomInfo());
        }

        public void OnConnected() { }
        public void OnConnectedToMaster() { }
        public void OnDisconnected(DisconnectCause cause) { }
        public void OnRegionListReceived(RegionHandler regionHandler) { }
        public void OnCustomAuthenticationResponse(System.Collections.Generic.Dictionary<string, object> data) { }
        public void OnCustomAuthenticationFailed(string debugMessage) { }
        public void OnFriendListUpdate(System.Collections.Generic.List<FriendInfo> friendList) { }
        public void OnCreatedRoom() { }
        public void OnCreateRoomFailed(short returnCode, string message) { }
        public void OnJoinRoomFailed(short returnCode, string message) { }
        public void OnJoinRandomFailed(short returnCode, string message) { }
        public void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesChanged) { }
        public void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps) { }
        public void OnMasterClientSwitched(Player newMasterClient) { }
        public void OnPreLeavingRoom() { }
    }

    public class GorillaRPCClient
    {
        private NamedPipeClientStream pipe;
        private string clientId;
        private int nonce;
        private bool ready;

        public bool IsConnected => pipe != null && pipe.IsConnected && ready;

        public void Initialize(string id)
        {
            clientId = id;
            Connect();
        }

        private void Connect()
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut);
                    pipe.Connect(1000);
                    if (pipe.IsConnected)
                    {
                        Handshake();
                        return;
                    }
                }
                catch { }
            }
        }

        private void Handshake()
        {
            Send(0, $@"{{""v"":1,""client_id"":""{clientId}""}}");
            ready = Read() != null;
        }

        public void SetPresence(string details, string state, string imageKey, string imageText)
        {
            if (!IsConnected) return;

            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;

            string json =
$@"{{""cmd"":""SET_ACTIVITY"",""args"":{{""pid"":{pid},""activity"":{{""details"":""{Escape(details)}"",""state"":""{Escape(state)}"",""assets"":{{""large_image"":""{imageKey}"",""large_text"":""{Escape(imageText)}""}}}}}},""nonce"":""{++nonce}""}}";

            Send(1, json);
        }

        private void Send(int op, string json)
        {
            byte[] data = Encoding.UTF8.GetBytes(json);
            using (BinaryWriter w = new BinaryWriter(pipe, Encoding.UTF8, true))
            {
                w.Write(op);
                w.Write(data.Length);
                w.Write(data);
                w.Flush();
            }
        }

        private byte[] Read()
        {
            try
            {
                byte[] header = new byte[8];
                pipe.Read(header, 0, 8);
                int len = BitConverter.ToInt32(header, 4);
                byte[] data = new byte[len];
                pipe.Read(data, 0, len);
                return data;
            }
            catch { return null; }
        }

        public void Update()
        {
            if (pipe != null && !pipe.IsConnected)
            {
                ready = false;
                Connect();
            }
        }

        public void Dispose()
        {
            try
            {
                Send(1, $@"{{""cmd"":""SET_ACTIVITY"",""args"":{{""pid"":{System.Diagnostics.Process.GetCurrentProcess().Id}}}}}");
                pipe?.Close();
            }
            catch { }
            pipe?.Dispose();
            ready = false;
        }

        private string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
    
    public class HarmonyPatches
    {
        private static Harmony instance;

        public static bool IsPatched { get; private set; }
        public const string InstanceId = PluginInfo.GUID;

        internal static void ApplyHarmonyPatches()
        {
            if (!IsPatched)
            {
                if (instance == null)
                {
                    instance = new Harmony(InstanceId);
                }

                instance.PatchAll(Assembly.GetExecutingAssembly());
                IsPatched = true;
            }
        }

        internal static void RemoveHarmonyPatches()
        {
            if (instance != null && IsPatched)
            {
                instance.UnpatchSelf();
                IsPatched = false;
            }
        }
    }
}