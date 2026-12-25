using UnityEngine;

namespace TungTung
{
    internal class HandTracker
    {
        private const int Samples = 6;

        public readonly bool IsLeft;
        public Transform Transform;
        public TungObject Held;

        public bool TriggerDown;
        public bool GripDown;
        public float NextSpawnTime;

        private readonly Vector3[] positions = new Vector3[Samples];
        private readonly Quaternion[] rotations = new Quaternion[Samples];
        private readonly float[] times = new float[Samples];
        private int head = -1, count;

        public HandTracker(bool isLeft) { IsLeft = isLeft; }

        public Vector3 Position => Transform != null ? Transform.position : Vector3.zero;

        public void Sample(Transform t)
        {
            if (t != Transform) { Transform = t; count = 0; }
            if (t == null) return;
            head = (head + 1) % Samples;
            positions[head] = t.position;
            rotations[head] = t.rotation;
            times[head] = Time.time;
            if (count < Samples) count++;
        }

        private int Oldest => (head - count + 1 + Samples) % Samples;

        public Vector3 Velocity
        {
            get
            {
                if (count < 2) return Vector3.zero;
                int o = Oldest;
                float dt = times[head] - times[o];
                return dt > 1e-4f ? (positions[head] - positions[o]) / dt : Vector3.zero;
            }
        }

        public Vector3 AngularVelocity
        {
            get
            {
                if (count < 2) return Vector3.zero;
                int o = Oldest;
                float dt = times[head] - times[o];
                if (dt <= 1e-4f) return Vector3.zero;
                Quaternion d = rotations[head] * Quaternion.Inverse(rotations[o]);
                d.ToAngleAxis(out float angle, out Vector3 axis);
                if (float.IsNaN(axis.x) || float.IsInfinity(axis.x)) return Vector3.zero;
                if (angle > 180f) angle -= 360f;
                return axis * (angle * Mathf.Deg2Rad / dt);
            }
        }
    }
}
