using System.Collections.Generic;
using GorillaLocomotion;
using MonoSandbox.Networking;
using UnityEngine;

namespace TungTung
{
    internal class TungManager : MonoBehaviour
    {
        private const float TriggerPress = 0.55f, TriggerRelease = 0.35f;
        private const float GripPress = 0.6f, GripRelease = 0.4f;
        private const float HandRadius = 0.05f;
        private const float GrabReach = 0.07f;
        private const float StealDelay = 0.5f;

        private TungSettings settings;
        private readonly List<TungObject> tungs = new List<TungObject>();
        private readonly HandTracker left = new HandTracker(true);
        private readonly HandTracker right = new HandTracker(false);
        private Collider[] playerColliders = new Collider[0];

        public int Count => tungs.Count;
        public bool Active { get; private set; }
        public string Status { get; private set; } = "WAITING FOR GAME";

        public void Init(TungSettings s)
        {
            settings = s;
            settings.Changed += OnSettingsChanged;
        }

        private void OnSettingsChanged()
        {
            if (!settings.Enabled.Value) ClearAll();
            while (tungs.Count > settings.MaxTungs.Value) RemoveAt(0);
        }

        private void OnDestroy()
        {
            if (settings != null) settings.Changed -= OnSettingsChanged;
            ClearAll();
        }

        private void Update()
        {
            GorillaTagger tagger = GorillaTagger.Instance;
            ControllerInputPoller input = ControllerInputPoller.instance;
            GTPlayer player = GTPlayer.Instance;
            if (tagger == null || input == null || player == null) { Status = "WAITING FOR GAME"; Active = false; return; }

            if (TungFactory.TungLayer < 0) TungFactory.ChooseLayer(player);
            if (playerColliders.Length == 0)
                playerColliders = new Collider[] { player.bodyCollider, player.headCollider, tagger.bodyCollider, tagger.headCollider };

            PruneDestroyed();

            Active = settings.Enabled.Value;
            Status = Active ? "ACTIVE" : "MOD DISABLED";

            left.Sample(tagger.leftHandTransform);
            right.Sample(tagger.rightHandTransform);

            if (!Active)
            {
                if (tungs.Count > 0) ClearAll();
                left.TriggerDown = input.leftControllerIndexFloat > TriggerPress;
                right.TriggerDown = input.rightControllerIndexFloat > TriggerPress;
                left.GripDown = input.leftControllerGripFloat > GripPress;
                right.GripDown = input.rightControllerGripFloat > GripPress;
                return;
            }

            HandleHand(left, input.leftControllerIndexFloat, input.leftControllerGripFloat, player);
            HandleHand(right, input.rightControllerIndexFloat, input.rightControllerGripFloat, player);

            Vector3 head = player.headCollider.transform.position;
            for (int i = tungs.Count - 1; i >= 0; i--)
            {
                Vector3 p = tungs[i].transform.position;
                if (tungs[i].Tag.IsMine && (p - head).sqrMagnitude > 400f * 400f) RemoveAt(i);
            }
        }

        private void LateUpdate()
        {
            if (left.Held != null) left.Held.FollowHand();
            if (right.Held != null) right.Held.FollowHand();
        }

        private void FixedUpdate()
        {
            if (!Active) return;
            GTPlayer player = GTPlayer.Instance;
            float scale = player != null ? player.scale : 1f;
            PushWithHand(left, scale);
            PushWithHand(right, scale);
        }

        private void HandleHand(HandTracker hand, float trigger, float grip, GTPlayer player)
        {
            if (hand.Transform == null) return;

            bool gripWas = hand.GripDown;
            hand.GripDown = gripWas ? grip > GripRelease : grip > GripPress;
            if (hand.GripDown && !gripWas && hand.Held == null)
            {
                TungObject target = FindGrabTarget(hand.Position, player.scale);
                if (target != null) target.Hold(hand);
            }
            else if (!hand.GripDown && gripWas && hand.Held != null)
            {
                hand.Held.Release(true);
            }

            bool trigWas = hand.TriggerDown;
            hand.TriggerDown = trigWas ? trigger > TriggerRelease : trigger > TriggerPress;
            if (!hand.TriggerDown) return;

            if (settings.RapidFire.Value)
            {
                float interval = 1f / Mathf.Max(0.1f, settings.SpawnRate.Value);
                if (!trigWas) hand.NextSpawnTime = Time.time;
                if (Time.time >= hand.NextSpawnTime)
                {
                    TrySpawn(hand, player);
                    hand.NextSpawnTime = Mathf.Max(hand.NextSpawnTime + interval, Time.time - interval);
                }
            }
            else if (!trigWas)
            {
                TrySpawn(hand, player);
            }
        }

        private TungObject FindGrabTarget(Vector3 handPos, float playerScale)
        {
            TungObject best = null;
            float bestDist = GrabReach * playerScale;
            foreach (TungObject t in TungObject.All)
            {
                if (t.Col == null || t.Tag == null || t.Tag.Parts == null) continue;
                float d = Vector3.Distance(t.Col.ClosestPoint(handPos), handPos);
                if (d < bestDist) { bestDist = d; best = t; }
            }
            return best;
        }

        private void PushWithHand(HandTracker hand, float playerScale)
        {
            if (hand.Transform == null) return;
            Vector3 hp = hand.Position;
            Vector3 hv = hand.Velocity;
            float reach = HandRadius * playerScale;
            foreach (TungObject t in TungObject.All)
            {
                if (t.Body == null || t.Tag == null || t.Tag.Parts == null || t.Tag.Held) continue;
                Vector3 cp = t.Col.ClosestPoint(hp);
                Vector3 toTung = cp - hp;
                float d = toTung.magnitude;
                if (d > reach) continue;

                if (!t.Tag.IsMine)
                {
                    if (Time.time < t.Tag.OwnerChangedAt + StealDelay) continue;
                    SandboxNetworking.TakeOwnership(t.Tag);
                }
                if (t.Body.isKinematic) continue;

                Vector3 dir = d > 1e-4f ? toTung / d : (t.Body.worldCenterOfMass - hp).normalized;
                if (dir.sqrMagnitude < 0.5f) dir = Vector3.up;

                Vector3 relative = hv - t.Body.linearVelocity;
                float approach = Vector3.Dot(relative, dir);
                if (approach > 0f)
                {
                    Vector3 tangential = Vector3.ProjectOnPlane(relative, dir) * 0.15f;
                    t.Body.AddForceAtPosition((dir * approach * 1.05f + tangential) * t.Body.mass, cp, ForceMode.Impulse);
                }
                float overlap = reach - d;
                if (overlap > 0f) t.Body.AddForce(dir * overlap * 6f, ForceMode.VelocityChange);
            }
        }

        private void TrySpawn(HandTracker hand, GTPlayer player)
        {
            float size = settings.TungSize.Value;
            float radius = TungFactory.Radius * size;
            if (!TryFindSpawnPoint(hand, player, radius, out Vector3 center)) return;

            while (tungs.Count >= settings.MaxTungs.Value) RemoveAt(0);

            Vector3 head = player.headCollider.transform.position;
            Vector3 look = Vector3.ProjectOnPlane(head - center, Vector3.up);
            Quaternion rot = look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look.normalized, Vector3.up) : Quaternion.identity;

            TungObject tung = SandboxNetworking.Spawn("Tung", center, Vector3.up, rot, size, hand.Velocity * 0.6f).GetComponent<TungObject>();
            tung.IgnorePlayer(playerColliders);
            tungs.Add(tung);
        }

        private bool TryFindSpawnPoint(HandTracker hand, GTPlayer player, float radius, out Vector3 center)
        {
            Vector3 hp = hand.Position;
            Vector3 bodyC = player.bodyCollider.bounds.center;
            Vector3 away = new Vector3(hp.x - bodyC.x, 0f, hp.z - bodyC.z);
            if (away.sqrMagnitude < 1e-4f) away = Vector3.ProjectOnPlane(player.headCollider.transform.forward, Vector3.up);
            away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.forward;
            Vector3 fwd = Vector3.ProjectOnPlane(hand.Transform.forward, Vector3.up);
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : away;

            float clear = radius + 0.05f * player.scale;
            Vector3[] candidates =
            {
                hp + away * clear,
                hp + (away + fwd).normalized * clear,
                hp + away * clear + Vector3.up * clear * 0.6f,
                hp + fwd * clear,
                hp + Vector3.up * clear,
                hp + away * clear * 1.7f,
                hp + away * clear - Vector3.up * clear * 0.5f,
                hp - fwd * clear,
            };

            int geomMask = TungFactory.CollisionMask & ~(1 << TungFactory.TungLayer);
            foreach (Vector3 c in candidates)
            {
                if (Physics.CheckSphere(c, radius * 0.95f, geomMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(hp, c, geomMask, QueryTriggerInteraction.Ignore)) continue;
                if (OverlapsPlayer(c, radius)) continue;
                center = c;
                return true;
            }
            center = default;
            return false;
        }

        private bool OverlapsPlayer(Vector3 c, float radius)
        {
            float min = radius + 0.02f;
            foreach (Collider col in playerColliders)
            {
                if (col == null || !col.enabled) continue;
                if ((col.ClosestPoint(c) - c).sqrMagnitude < min * min) return true;
            }
            return false;
        }

        private void PruneDestroyed()
        {
            tungs.RemoveAll(t => t == null);
            if (left.Held == null) left.Held = null;
            if (right.Held == null) right.Held = null;
        }

        private void RemoveAt(int i)
        {
            TungObject t = tungs[i];
            tungs.RemoveAt(i);
            if (t == null) return;
            SandboxNetworking.Delete(t.Tag);
        }

        public void ClearAll()
        {
            PruneDestroyed();
            SandboxNetworking.Delete(tungs.ConvertAll(t => t.Tag).ToArray());
            tungs.Clear();
        }
    }
}
