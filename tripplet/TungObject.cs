using System.Collections.Generic;
using MonoSandbox.Networking;
using UnityEngine;

namespace TungTung
{
    internal class TungObject : MonoBehaviour
    {
        public static readonly List<TungObject> All = new List<TungObject>();

        public Rigidbody Body { get; private set; }
        public Collider Col { get; private set; }
        public HandTracker HeldBy { get; private set; }

        public NetworkedMonoObject Tag => netTag != null ? netTag : netTag = GetComponent<NetworkedMonoObject>();
        private NetworkedMonoObject netTag;

        private Vector3 holdLocalPos;
        private Quaternion holdLocalRot;

        public void Init(Rigidbody rb, Collider col)
        {
            Body = rb;
            Col = col;
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable()
        {
            All.Remove(this);
            Detach();
        }

        private void Detach()
        {
            if (HeldBy != null) HeldBy.Held = null;
            HeldBy = null;
        }

        public void IgnorePlayer(Collider[] playerColliders)
        {
            foreach (var pc in playerColliders)
                if (pc != null) Physics.IgnoreCollision(Col, pc, true);
        }

        public void Hold(HandTracker hand)
        {
            Detach();
            SandboxNetworking.TakeOwnership(Tag);
            Tag.Held = true;
            HeldBy = hand;
            hand.Held = this;

            Transform h = hand.Transform;
            holdLocalPos = Quaternion.Inverse(h.rotation) * (transform.position - h.position);
            holdLocalRot = Quaternion.Inverse(h.rotation) * transform.rotation;

            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
        }

        public void Release(bool applyThrow)
        {
            HandTracker hand = HeldBy;
            Detach();
            if (Body == null || !Tag.IsMine) return;
            Tag.Held = false;

            Body.isKinematic = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            if (applyThrow && hand != null)
            {
                Vector3 w = hand.AngularVelocity;
                Vector3 v = hand.Velocity + Vector3.Cross(w, Body.worldCenterOfMass - hand.Transform.position);
                Body.linearVelocity = Vector3.ClampMagnitude(v, 25f);
                Body.angularVelocity = Vector3.ClampMagnitude(w, 25f);
            }
            else
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.WakeUp();
        }

        public void FollowHand()
        {
            if (HeldBy == null || HeldBy.Transform == null) return;
            if (!Tag.IsMine)
            {
                Detach();
                Body.interpolation = RigidbodyInterpolation.Interpolate;
                return;
            }
            Transform h = HeldBy.Transform;
            Vector3 pos = h.position + h.rotation * holdLocalPos;
            Quaternion rot = h.rotation * holdLocalRot;
            transform.SetPositionAndRotation(pos, rot);
            Body.position = pos;
            Body.rotation = rot;
        }
    }
}
