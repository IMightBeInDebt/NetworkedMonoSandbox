using MonoSandbox.Networking;
using UnityEngine;

namespace MonoSandbox.Behaviours
{
    public abstract class Detonator : MonoBehaviour
    {
        protected NetworkedMonoObject Tag => _tag != null ? _tag : _tag = GetComponent<NetworkedMonoObject>();
        private NetworkedMonoObject _tag;
        private bool _exploded;

        public void Explode()
        {
            if (_exploded || Tag == null) return;
            SandboxNet.Raise(SandboxEventCode.Detonate, new object[] { Tag.Id, transform.position });
            Begin();
        }

        public void ExplodeAt(Vector3 position)
        {
            if (_exploded) return;
            transform.position = position;
            Begin();
        }

        private void Begin()
        {
            _exploded = true;
            Tag.Dead = true;
            OnExplode();
        }

        protected abstract void OnExplode();

        protected void ShowExplosion(GameObject prefab, float scale)
        {
            GetComponent<AudioSource>().Play();
            GetComponent<Renderer>().enabled = false;
            foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;

            GameObject explosion = Instantiate(prefab, transform);
            explosion.transform.localPosition = Vector3.zero;
            explosion.transform.localScale = Vector3.one * scale;
            Destroy(gameObject, 3f);
        }

        public static void Blast(Vector3 point, float radius, float force, float playerForce, float playerRadius, float playerLift = 0f)
        {
            Collider[] nearby = Physics.OverlapSphere(point, radius);
            foreach (Collider collider in nearby)
            {
                Rigidbody body = collider.GetComponent<Rigidbody>();
                if (body != null && force > 0f) body.AddExplosionForce(force, point, 8f);
            }
            foreach (Collider collider in nearby)
            {
                if (collider != null && collider.TryGetComponent(out Detonator other)) other.Explode();
            }

            Rigidbody player = GorillaLocomotion.GTPlayer.Instance.GetComponent<Rigidbody>();
            player.AddExplosionForce(playerForce * Mathf.Sqrt(player.mass), point, playerRadius, playerLift);
        }
    }
}
