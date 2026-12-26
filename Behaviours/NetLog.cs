using System.Collections.Generic;
using System.Linq;
using MonoSandbox.Networking;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace MonoSandbox.Behaviours
{
    // temporary: records what other players send
    [DefaultExecutionOrder(10000)]
    public class NetLog : MonoBehaviour
    {
        private readonly Dictionary<int, string> players = new Dictionary<int, string>();
        private static readonly Dictionary<string, int> received = new Dictionary<string, int>();
        private float nextNet;

        public static void Received(int actor, SandboxEventCode code)
        {
            string key = $"{actor}:{code}";
            received[key] = received.TryGetValue(key, out int count) ? count + 1 : 1;
        }

        private void LogNetwork()
        {
            if (Time.time < nextNet) return;
            nextNet = Time.time + 0.5f;
            foreach (Player player in PhotonNetwork.PlayerList)
            {
                string line = string.Join(" ", new[] { "MM_HasMenu", "MM_SandboxOn", "MM_Net", "MM_Build", "MM_State" }
                    .Select(key => $"{key}={(player.CustomProperties.TryGetValue(key, out object value) ? value : "-")}"));
                RemotePlayers.State state = RemotePlayers.State.Unpack(SandboxNet.StateOf(player));
                line += $" item={state.Item} menu={state.MenuOpen} shown={RemotePlayers.HeldBy(player.ActorNumber, state.Item) != null}";
                if (players.TryGetValue(player.ActorNumber, out string old) && old == line) continue;
                players[player.ActorNumber] = line;
                Plugin.Log.LogInfo($"[NET] player {player.ActorNumber} me={player.IsLocal} {line} t={Time.time:F1}");
            }
            if (received.Count == 0 || Time.time % 10f > 0.6f) return;
            Plugin.Log.LogInfo("[NET] received " + string.Join(" ", received.Select(pair => $"{pair.Key}x{pair.Value}")));
            received.Clear();
        }

        private void LateUpdate()
        {
            if (Plugin.InRoom && PhotonNetwork.InRoom) LogNetwork();
        }
    }
}
