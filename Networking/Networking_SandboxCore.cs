using System;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using MonoSandbox.Behaviours;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace MonoSandbox.Networking
{
    public enum SandboxEventCode : byte
    {
        Spawn = 1,
        Delete,
        State,
        Owner,
        Move,
        SyncRequest,
        SyncObject,
        Detonate,
        Shot,
        Airstrike,
        Weather,
    }

    public static class SandboxNet
    {
        private const byte EventBase = 160;

        private const string PropHasMenu = "MM_HasMenu";
        private const string PropSandboxOn = "MM_SandboxOn";
        private const string PropProtocol = "MM_Net";
        private const string PropState = "MM_State";
        private const string PropBuild = "MM_Build";
        private const int Protocol = 2;

        public static int LocalActor => PhotonNetwork.LocalPlayer.ActorNumber;

        public static bool TryDecode(byte rawCode, out SandboxEventCode code)
        {
            code = (SandboxEventCode)(byte)(rawCode - EventBase);
            return rawCode > EventBase && code <= SandboxEventCode.Weather;
        }

        public static void AnnouncePresence(bool sandboxEnabled)
        {
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable
            {
                { PropHasMenu, true },
                { PropSandboxOn, sandboxEnabled },
                { PropProtocol, sandboxEnabled ? (object)Protocol : null },
                { PropState, sandboxEnabled ? (object)0 : null },
                { PropBuild, sandboxEnabled ? PluginInfo.Version : null },
            });
        }

        public static void PublishState(int state) =>
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { PropState, state } });

        public static int StateOf(Player p) =>
            p.CustomProperties.TryGetValue(PropState, out object value) && value is int state ? state : 0;

        public static bool PlayerHasSandbox(Player p) =>
            p != null && p.CustomProperties.TryGetValue(PropProtocol, out object value) && value is int version && version == Protocol;

        public static void Raise(SandboxEventCode code, object data, bool reliable = true, Player target = null)
        {
            if (!Plugin.InRoom || !PhotonNetwork.InRoom) return;

            int[] targets = target != null
                ? new[] { target.ActorNumber }
                : PhotonNetwork.PlayerListOthers.Where(PlayerHasSandbox).Select(p => p.ActorNumber).ToArray();
            if (targets.Length == 0) return;

            PhotonNetwork.RaiseEvent((byte)(EventBase + (byte)code), data,
                new RaiseEventOptions { TargetActors = targets }, new SendOptions { Reliability = reliable });
        }
    }

    public class NetworkedMonoObject : MonoBehaviour
    {
        public class Part
        {
            public Transform Transform;
            public Rigidbody Body;
            public bool Frozen, Gravity;

            internal RigidbodyConstraints Constraints;
            internal CollisionDetectionMode Detection;
            internal bool Kinematic;

            internal bool HasTarget;
            internal Vector3 Position, Velocity;
            internal Quaternion Rotation;
            internal float ReceivedAt;
        }

        private const float FollowSpeed = 15f, MaxPrediction = 0.25f, SnapDistance = 3f;
        private const float ThrowTime = 2f, DrawRange = 10000f;

        public int Id;
        public int Owner, OwnerVersion;
        public float OwnerChangedAt;

        public string SpawnKey;
        public Vector3 SpawnPoint, SpawnNormal;
        public object[] SpawnArgs;

        public Color? Paint;
        public bool Dead;
        public bool Held;
        internal float NextIdleSend, ThrownUntil;

        public readonly List<NetworkedMonoObject> Links = new List<NetworkedMonoObject>();

        public Part[] Parts { get; private set; }

        private byte[] pendingFlags;

        public int Creator => Id >> 16;
        public bool IsMine => Owner == SandboxNet.LocalActor;
        private bool Pushing => IsMine && (Held || Time.time < ThrownUntil);

        public int IndexOf(Rigidbody body) => Parts == null ? -1 : Array.FindIndex(Parts, p => p.Body == body);

        private void FixedUpdate()
        {
            if (Parts == null)
            {
                Collect();
                ApplyOwnership(false);
            }
            if (!IsMine) Follow();
            else if (Pushing)
                foreach (Part part in Parts)
                    if (part.Body != null) part.Velocity = part.Body.linearVelocity;
        }

        private void Collect()
        {
            var parts = new List<Part>();
            if (transform.parent == RefCache.SandboxContainer.transform)
            {
                foreach (Rigidbody body in GetComponentsInChildren<Rigidbody>(true))
                {
                    if (body.GetComponentInParent<NetworkedMonoObject>(true) != this) continue;
                    if (body.gameObject != gameObject) body.gameObject.AddComponent<LimbHit>().Target = this;
                    parts.Add(new Part
                    {
                        Transform = body.transform, Body = body, Gravity = body.useGravity, Constraints = body.constraints,
                        Detection = body.collisionDetectionMode, Kinematic = body.isKinematic,
                    });
                }
                foreach (Part part in parts)
                    part.Body.interpolation = parts.Count == 1 ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                // the game never updates a moving root bone, so skinned meshes hang off something that stays still
                foreach (SkinnedMeshRenderer mesh in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    mesh.probeAnchor = mesh.rootBone;
                    mesh.rootBone = RefCache.SandboxContainer.transform;
                    mesh.localBounds = new Bounds(Vector3.zero, Vector3.one * DrawRange);
                }
                if (parts.Count == 0 && GetComponent<Enemy>() != null) parts.Add(new Part { Transform = transform });
            }
            Parts = parts.ToArray();

            if (pendingFlags != null) SetFlags(pendingFlags);
        }

        public void SetOwner(int owner, int version)
        {
            bool wasMine = IsMine;
            Owner = owner;
            OwnerVersion = version;
            OwnerChangedAt = Time.time;
            Held = false;
            if (Parts != null && wasMine != IsMine) ApplyOwnership(true);
        }

        private void ApplyOwnership(bool changed)
        {
            foreach (Part part in Parts)
            {
                part.HasTarget &= IsMine;
                Rigidbody body = part.Body;
                if (body == null) continue;
                if (IsMine)
                {
                    body.isKinematic = part.Kinematic;
                    body.collisionDetectionMode = part.Detection;
                    if (changed && !part.Kinematic)
                    {
                        body.linearVelocity = part.HasTarget ? part.Velocity : Vector3.zero;
                        body.WakeUp();
                    }
                }
                else
                {
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    body.isKinematic = true;
                }
            }
        }

        public void Throw()
        {
            Held = false;
            ThrownUntil = Time.time + ThrowTime;
        }

        internal void OnCollisionEnter(Collision collision)
        {
            if (!Pushing || collision.rigidbody == null) return;
            NetworkedMonoObject other = collision.rigidbody.GetComponentInParent<NetworkedMonoObject>();
            if (other == null || other.IsMine || other.Dead || other.Held || Time.time < other.OwnerChangedAt + 0.5f) return;
            SandboxNetworking.TakeOwnership(other);

            // the hit was solved against a kinematic body, so replay it now that the other object can move
            foreach (Part part in Parts)
                if (part.Body != null && !part.Body.isKinematic) part.Body.linearVelocity = part.Velocity;
        }

        internal void Receive(int index, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (Parts == null || index >= Parts.Length) return;
            Part part = Parts[index];
            part.Position = position;
            part.Rotation = rotation;
            part.Velocity = velocity;
            part.ReceivedAt = Time.time;
            part.HasTarget = true;
        }

        private void Follow()
        {
            float blend = 1f - Mathf.Exp(-FollowSpeed * Time.fixedDeltaTime);
            foreach (Part part in Parts)
            {
                if (!part.HasTarget || part.Transform == null) continue;

                Vector3 goal = part.Position + part.Velocity * Mathf.Min(Time.time - part.ReceivedAt, MaxPrediction);
                Vector3 from = part.Body != null ? part.Body.position : part.Transform.position;
                Quaternion fromRotation = part.Body != null ? part.Body.rotation : part.Transform.rotation;
                bool snap = (goal - from).sqrMagnitude > SnapDistance * SnapDistance;
                Vector3 position = snap ? goal : Vector3.Lerp(from, goal, blend);
                Quaternion rotation = snap ? part.Rotation : Quaternion.Slerp(fromRotation, part.Rotation, blend);

                if (part.Body == null) part.Transform.SetPositionAndRotation(position, rotation);
                else if (snap)
                {
                    part.Body.position = position;
                    part.Body.rotation = rotation;
                }
                else
                {
                    part.Body.MovePosition(position);
                    part.Body.MoveRotation(rotation);
                }
            }
        }

        public void SetFrozen(int index, bool frozen)
        {
            Part part = Parts[index];
            part.Frozen = frozen;
            part.Body.constraints = frozen ? RigidbodyConstraints.FreezeAll : part.Constraints;
        }

        public void SetGravity(int index, bool gravity)
        {
            Parts[index].Gravity = gravity;
            Parts[index].Body.useGravity = gravity;
        }

        public void SetPaint(Color color)
        {
            Renderer target = GetComponent<Renderer>();
            if (target == null) target = GetComponentInChildren<Renderer>();
            if (target == null) return;
            Paint = color;
            target.material.color = color;
        }

        internal object[] PackState()
        {
            byte[] flags = Parts == null ? new byte[0] : Parts.Select(p => (byte)((p.Frozen ? 1 : 0) | (p.Gravity ? 2 : 0))).ToArray();
            float[] paint = Paint is Color c ? new[] { c.r, c.g, c.b, c.a } : new float[0];
            Enemy enemy = GetComponent<Enemy>();
            return new object[] { flags, paint, enemy != null ? enemy.Health : 0f };
        }

        internal void UnpackState(object[] state)
        {
            var flags = (byte[])state[0];
            var paint = (float[])state[1];
            if (Parts == null) pendingFlags = flags;
            else SetFlags(flags);
            if (paint.Length == 4) SetPaint(new Color(paint[0], paint[1], paint[2], paint[3]));
            Enemy enemy = GetComponent<Enemy>();
            if (enemy != null) enemy.Health = (float)state[2];
        }

        private void SetFlags(byte[] flags)
        {
            for (int i = 0; i < Parts.Length && i < flags.Length; i++)
            {
                if (Parts[i].Body == null) continue;
                SetFrozen(i, (flags[i] & 1) != 0);
                SetGravity(i, (flags[i] & 2) != 0);
            }
        }

        private void OnDestroy() => SandboxObjects.Forget(this);
    }

    public class LimbHit : MonoBehaviour
    {
        public NetworkedMonoObject Target;

        private void OnCollisionEnter(Collision collision) => Target.OnCollisionEnter(collision);
    }

    public delegate GameObject SandboxSpawnFactory(Vector3 point, Vector3 normal, object[] args);

    public static class SandboxObjects
    {
        private static readonly Dictionary<int, NetworkedMonoObject> objects = new Dictionary<int, NetworkedMonoObject>();
        private static readonly Dictionary<string, SandboxSpawnFactory> factories = new Dictionary<string, SandboxSpawnFactory>();
        private static ushort counter;

        public static IEnumerable<NetworkedMonoObject> All => objects.Values.Where(o => o != null);

        public static void RegisterFactory(string key, SandboxSpawnFactory factory) => factories[key] = factory;

        public static bool HasFactory(string key) => factories.ContainsKey(key);

        public static GameObject Create(string key, Vector3 point, Vector3 normal, object[] args) => factories[key](point, normal, args);

        public static int NextId()
        {
            int id;
            do id = SandboxNet.LocalActor << 16 | counter++;
            while (objects.ContainsKey(id));
            return id;
        }

        public static NetworkedMonoObject Register(GameObject obj, int id, string key, Vector3 point, Vector3 normal, object[] args)
        {
            var tag = obj.AddComponent<NetworkedMonoObject>();
            tag.Id = id;
            tag.Owner = tag.Creator;
            tag.SpawnKey = key;
            tag.SpawnPoint = point;
            tag.SpawnNormal = normal;
            tag.SpawnArgs = args;
            objects[id] = tag;
            return tag;
        }

        public static NetworkedMonoObject Get(int id) => objects.TryGetValue(id, out var obj) && obj != null ? obj : null;

        public static void Forget(NetworkedMonoObject tag)
        {
            if (objects.TryGetValue(tag.Id, out var known) && ReferenceEquals(known, tag)) objects.Remove(tag.Id);
        }

        public static void Clear() => objects.Clear();

        public static bool TryGetPointedAt(RaycastHit hit, out NetworkedMonoObject tag, out int part)
        {
            tag = null;
            part = -1;
            if (hit.rigidbody == null) return false;
            tag = hit.rigidbody.GetComponentInParent<NetworkedMonoObject>();
            part = tag != null && !tag.Dead ? tag.IndexOf(hit.rigidbody) : -1;
            return part >= 0;
        }

        public static bool TryGetPart(object id, object index, out NetworkedMonoObject tag, out NetworkedMonoObject.Part part)
        {
            tag = Get((int)id);
            part = tag != null && tag.Parts != null ? tag.Parts.ElementAtOrDefault((int)index) : null;
            return part != null && part.Body != null;
        }
    }
}
