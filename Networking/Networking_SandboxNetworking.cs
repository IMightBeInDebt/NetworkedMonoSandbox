using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ExitGames.Client.Photon;
using MonoSandbox.Behaviours;
using MonoSandbox.Behaviours.Managers;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace MonoSandbox.Networking
{
    public class SandboxNetworking : MonoBehaviourPunCallbacks, IOnEventCallback
    {
        private const float SendInterval = 0.1f, IdleInterval = 1f;
        private const float PendingTimeout = 10f, SyncCooldown = 2f;
        private const float KillHeight = -500f, MaxCoordinate = 100000f;
        private const int PartBytes = 32, PartsPerPacket = 30;
        private const int PartsPerSend = PartsPerPacket * 3;
        private const int MaxObjectsPerPlayer = 400;

        private class PendingSpawn
        {
            public int Sender;
            public object[] Data;
            public float ExpiresAt;
        }

        private static readonly List<PendingSpawn> pending = new List<PendingSpawn>();
        private static readonly Dictionary<int, float> lastSync = new Dictionary<int, float>();
        private float nextSend;
        private int cursor;

        public static GameObject Spawn(string key, Vector3 point, Vector3 normal, params object[] args)
        {
            GameObject obj = SandboxObjects.Create(key, point, normal, args);
            if (obj == null) return null;
            int id = SandboxObjects.NextId();
            SandboxObjects.Register(obj, id, key, point, normal, args);
            SandboxNet.Raise(SandboxEventCode.Spawn, new object[] { id, key, point, normal, args });
            return obj;
        }

        public static void Delete(params NetworkedMonoObject[] tags)
        {
            tags = tags.Where(t => t != null).ToArray();
            if (tags.Length == 0) return;
            SandboxNet.Raise(SandboxEventCode.Delete, tags.Select(t => t.Id).ToArray());
            foreach (NetworkedMonoObject tag in tags) Destroy(tag.gameObject);
        }

        public static void DeleteOwn(string spawnKey) =>
            Delete(SandboxObjects.All.Where(t => t.SpawnKey == spawnKey && t.Creator == SandboxNet.LocalActor).ToArray());

        public static void SendState(NetworkedMonoObject tag) =>
            SandboxNet.Raise(SandboxEventCode.State, new object[] { tag.Id, tag.PackState() });

        public static void TakeOwnership(NetworkedMonoObject tag)
        {
            var group = new List<NetworkedMonoObject> { tag };
            for (int i = 0; i < group.Count; i++)
                group.AddRange(group[i].Links.Where(l => l != null && !group.Contains(l)).Distinct().ToArray());
            group.RemoveAll(t => t.IsMine);
            if (group.Count == 0) return;

            foreach (NetworkedMonoObject t in group) t.SetOwner(SandboxNet.LocalActor, t.OwnerVersion + 1);
            SandboxNet.Raise(SandboxEventCode.Owner, new object[]
            {
                group.Select(t => t.Id).ToArray(), group.Select(t => t.OwnerVersion).ToArray(),
            });
        }

        public static void RequestFullSync() => SandboxNet.Raise(SandboxEventCode.SyncRequest, null);

        public static void Clear()
        {
            foreach (Transform child in RefCache.SandboxContainer.transform) Destroy(child.gameObject);
            SandboxObjects.Clear();
            pending.Clear();
            lastSync.Clear();
        }

        private void Update()
        {
            if (!Plugin.InRoom) return;
            RetryPending();

            if (Time.time < nextSend) return;
            nextSend = Time.time + SendInterval;
            SendMoves();
        }

        private void SendMoves()
        {
            NetworkedMonoObject[] mine = SandboxObjects.All.Where(t => t.IsMine && !t.Dead && t.Parts != null && t.Parts.Length > 0).ToArray();
            if (mine.Length == 0) return;

            int sent = 0, inPacket = 0;
            var buffer = new MemoryStream(PartBytes * PartsPerPacket);
            var writer = new BinaryWriter(buffer);
            for (int step = 0; step < mine.Length && sent < PartsPerSend; step++)
            {
                NetworkedMonoObject tag = mine[cursor++ % mine.Length];
                if (tag.Parts.All(p => p.Transform == null || p.Transform.position.y < KillHeight))
                {
                    Delete(tag);
                    continue;
                }

                bool awake = tag.Held || tag.Parts.Any(p => p.Body == null || !p.Body.IsSleeping());
                if (!awake && Time.time < tag.NextIdleSend) continue;
                tag.NextIdleSend = awake ? 0f : Time.time + IdleInterval;

                for (int i = 0; i < tag.Parts.Length && i < 256; i++)
                {
                    if (tag.Parts[i].Transform == null) continue;
                    WritePart(writer, tag, i);
                    sent++;
                    if (++inPacket < PartsPerPacket) continue;
                    Flush();
                }
            }
            if (inPacket > 0) Flush();

            void Flush()
            {
                writer.Flush();
                SandboxNet.Raise(SandboxEventCode.Move, buffer.ToArray(), false);
                buffer.SetLength(0);
                inPacket = 0;
            }
        }

        private static void WritePart(BinaryWriter writer, NetworkedMonoObject tag, int index)
        {
            NetworkedMonoObject.Part part = tag.Parts[index];
            Vector3 position = part.Transform.position;
            Quaternion rotation = part.Transform.rotation;
            Vector3 velocity = part.Body != null && !part.Body.isKinematic ? part.Body.linearVelocity : Vector3.zero;

            writer.Write(tag.Id);
            writer.Write((byte)index);
            writer.Write(tag.Held);
            writer.Write(position.x); writer.Write(position.y); writer.Write(position.z);
            for (int i = 0; i < 4; i++) writer.Write((short)(Mathf.Clamp(rotation[i], -1f, 1f) * short.MaxValue));
            for (int i = 0; i < 3; i++) writer.Write(Mathf.FloatToHalf(velocity[i]));
        }

        private static void HandleMove(int sender, byte[] data)
        {
            var reader = new BinaryReader(new MemoryStream(data));
            for (int n = data.Length / PartBytes; n > 0; n--)
            {
                NetworkedMonoObject tag = SandboxObjects.Get(reader.ReadInt32());
                int index = reader.ReadByte();
                bool held = reader.ReadBoolean();
                var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var rotation = new Quaternion(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
                var velocity = new Vector3(Mathf.HalfToFloat(reader.ReadUInt16()), Mathf.HalfToFloat(reader.ReadUInt16()), Mathf.HalfToFloat(reader.ReadUInt16()));

                if (tag == null || tag.Owner != sender || tag.Dead || !IsSane(position) || !IsSane(velocity)) continue;
                tag.Held = held;
                tag.Receive(index, position, rotation.normalized, velocity);
            }
        }

        private static bool IsSane(Vector3 v) =>
            Mathf.Abs(v.x) < MaxCoordinate && Mathf.Abs(v.y) < MaxCoordinate && Mathf.Abs(v.z) < MaxCoordinate;

        public void OnEvent(EventData photonEvent)
        {
            if (!Plugin.InRoom || !SandboxNet.TryDecode(photonEvent.Code, out SandboxEventCode code)) return;
            Player sender = PhotonNetwork.CurrentRoom?.GetPlayer(photonEvent.Sender);
            if (!SandboxNet.PlayerHasSandbox(sender)) return;
            NetLog.Received(photonEvent.Sender, code);

            try { Handle(code, sender, photonEvent.CustomData); }
            catch (Exception e) { Plugin.Log.LogWarning($"Ignored a bad {code} event from player {photonEvent.Sender}: {e.Message}"); }
        }

        private static void Handle(SandboxEventCode code, Player sender, object payload)
        {
            int actor = sender.ActorNumber;
            var data = payload as object[];
            NetworkedMonoObject tag;
            switch (code)
            {
                case SandboxEventCode.Spawn:
                case SandboxEventCode.SyncObject:
                    HandleSpawn(actor, data);
                    break;

                case SandboxEventCode.Delete:
                    foreach (int id in (int[])payload)
                    {
                        pending.RemoveAll(p => (int)p.Data[0] == id);
                        tag = SandboxObjects.Get(id);
                        if (tag != null) Destroy(tag.gameObject);
                    }
                    break;

                case SandboxEventCode.State:
                    tag = SandboxObjects.Get((int)data[0]);
                    if (tag != null) tag.UnpackState((object[])data[1]);
                    break;

                case SandboxEventCode.Owner:
                    var ids = (int[])data[0];
                    var versions = (int[])data[1];
                    for (int i = 0; i < ids.Length; i++)
                    {
                        tag = SandboxObjects.Get(ids[i]);
                        if (tag != null && (versions[i] > tag.OwnerVersion || (versions[i] == tag.OwnerVersion && actor < tag.Owner)))
                            tag.SetOwner(actor, versions[i]);
                    }
                    break;

                case SandboxEventCode.Move:
                    HandleMove(actor, (byte[])payload);
                    break;

                case SandboxEventCode.SyncRequest:
                    SendFullSync(sender);
                    break;

                case SandboxEventCode.Detonate:
                    tag = SandboxObjects.Get((int)data[0]);
                    var at = (Vector3)data[1];
                    if (tag != null && IsSane(at) && tag.TryGetComponent(out Detonator detonator)) detonator.ExplodeAt(at);
                    break;

                case SandboxEventCode.Shot:
                    WeaponManager.Instance.PlayRemoteShot(actor, (int)data[0], (Vector3)data[1], (Vector3)data[2], (int)data[3], (int)data[4]);
                    break;

                case SandboxEventCode.Airstrike:
                    if (IsSane((Vector3)payload)) AirStrikeManager.Instance.SpawnAirstrike((Vector3)payload);
                    break;

                case SandboxEventCode.Weather:
                    UtilsManager.SetWeather((int)payload);
                    break;
            }
        }

        private static bool HandleSpawn(int sender, object[] data, bool retry = false)
        {
            int id = (int)data[0];
            var key = (string)data[1];
            if (id >> 16 != sender || SandboxObjects.Get(id) != null || !SandboxObjects.HasFactory(key)) return true;
            if (SandboxObjects.All.Count(t => t.Creator == sender) >= MaxObjectsPerPlayer) return true;

            var point = (Vector3)data[2];
            var normal = (Vector3)data[3];
            var args = (object[])data[4];
            if (!IsSane(point) || !IsSane(normal)) return true;

            GameObject obj = SandboxObjects.Create(key, point, normal, args);
            if (obj == null)
            {
                if (!retry) pending.Add(new PendingSpawn { Sender = sender, Data = data, ExpiresAt = Time.time + PendingTimeout });
                return false;
            }

            NetworkedMonoObject tag = SandboxObjects.Register(obj, id, key, point, normal, args);
            if (data.Length < 8) return true;
            int owner = (int)data[5];
            bool ownerHere = PhotonNetwork.CurrentRoom.GetPlayer(owner) != null;
            tag.SetOwner(ownerHere ? owner : sender, (int)data[6]);
            tag.UnpackState((object[])data[7]);
            return true;
        }

        private static void RetryPending()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                PendingSpawn spawn = pending[i];
                bool done = Time.time > spawn.ExpiresAt;
                try { done |= HandleSpawn(spawn.Sender, spawn.Data, true); }
                catch (Exception e)
                {
                    done = true;
                    Plugin.Log.LogWarning($"Ignored a bad spawn from player {spawn.Sender}: {e.Message}");
                }
                if (done) pending.RemoveAt(i);
            }
        }

        private static void SendFullSync(Player requester)
        {
            if (lastSync.TryGetValue(requester.ActorNumber, out float last) && Time.time < last + SyncCooldown) return;
            lastSync[requester.ActorNumber] = Time.time;

            foreach (NetworkedMonoObject tag in SandboxObjects.All.Where(t => !t.Dead).OrderBy(t => t.Id))
            {
                tag.NextIdleSend = 0f;
                if (tag.Creator != SandboxNet.LocalActor) continue;
                SandboxNet.Raise(SandboxEventCode.SyncObject, new object[]
                {
                    tag.Id, tag.SpawnKey, tag.SpawnPoint, tag.SpawnNormal, tag.SpawnArgs, tag.Owner, tag.OwnerVersion, tag.PackState(),
                }, true, requester);
            }
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            int left = otherPlayer.ActorNumber;
            pending.RemoveAll(p => p.Sender == left);
            foreach (NetworkedMonoObject tag in SandboxObjects.All.ToArray())
            {
                if (tag.Creator == left) Destroy(tag.gameObject);
                else if (tag.Owner == left) tag.SetOwner(tag.Creator, tag.OwnerVersion + 1);
            }
        }
    }
}
