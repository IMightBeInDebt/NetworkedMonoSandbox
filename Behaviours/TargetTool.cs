using MonoSandbox.Behaviours.Managers;
using MonoSandbox.Networking;
using UnityEngine;

namespace MonoSandbox.Behaviours
{
    public abstract class TargetTool : MonoBehaviour
    {
        public bool editMode;

        private GameObject cursor;
        private bool canUse;

        protected abstract void Use(NetworkedMonoObject target, int part, RaycastHit hit);

        protected virtual GameObject CreateCursor()
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
            Destroy(sphere.GetComponent<Collider>());
            return sphere;
        }

        private void Update()
        {
            if (!editMode)
            {
                if (cursor != null) Destroy(cursor);
                return;
            }
            if (cursor == null)
            {
                cursor = CreateCursor();
                cursor.GetComponent<Renderer>().material = new Material(RefCache.Selection);
            }

            if (cursor.activeSelf != RefCache.HitExists) cursor.SetActive(RefCache.HitExists);
            bool allowed = SandboxObjects.TryGetPointedAt(RefCache.Hit, out NetworkedMonoObject target, out int part);
            if (RefCache.HitExists)
            {
                cursor.transform.position = RefCache.Hit.point;
                cursor.transform.forward = -RefCache.Hit.normal;
                cursor.GetComponent<Renderer>().material.color = allowed ? ThemeManager.CursorColor : ThemeManager.CursorBlocked;
            }

            if (!InputHandling.RightPrimary) canUse = true;
            else if (canUse && allowed)
            {
                canUse = false;
                Use(target, part, RefCache.Hit);
                HapticManager.Haptic(HapticManager.HapticType.Create);
            }
        }
    }
}
