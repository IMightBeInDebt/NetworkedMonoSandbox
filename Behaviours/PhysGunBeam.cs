using UnityEngine;

namespace MonoSandbox.Behaviours
{
    [DefaultExecutionOrder(10000)]
    public class PhysGunBeam : MonoBehaviour
    {
        private const int Points = 16;
        private const float Range = 2000f, MissLength = 30f;

        private static readonly Vector3 Muzzle = new Vector3(-0.0014f, 0.00108f, 0.01f);
        private static readonly Color Idle = new Color(1f, 0.55f, 0.1f, 0.35f), Active = new Color(0.25f, 0.75f, 1f, 0.9f);

        public Vector3 End;
        public bool Grabbing;

        private LineRenderer line;

        private void Awake()
        {
            GameObject obj = new GameObject("Beam");
            obj.transform.SetParent(transform, false);
            line = obj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.positionCount = Points;
        }

        public static bool Aim(Transform hand, out RaycastHit hit) =>
            Physics.Raycast(hand.position, hand.up, out hit, Range, RefCache.AimMask);

        public void PointAt(Transform hand, bool hitExists, RaycastHit hit)
        {
            Grabbing = false;
            End = hitExists ? hit.point : hand.position + hand.up * MissLength;
        }

        private void LateUpdate()
        {
            line.startColor = line.endColor = Grabbing ? Active : Idle;
            line.widthMultiplier = Grabbing ? 0.03f + 0.01f * Mathf.Sin(Time.time * 25f) : 0.008f;

            Vector3 start = transform.TransformPoint(Muzzle);
            Vector3 bend = start + transform.forward * (Vector3.Distance(start, End) * 0.5f);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                line.SetPosition(i, Vector3.Lerp(Vector3.Lerp(start, bend, t), Vector3.Lerp(bend, End, t), t));
            }
        }
    }
}
