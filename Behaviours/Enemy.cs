using System.Linq;
using MonoSandbox.Networking;
using UnityEngine;

namespace MonoSandbox.Behaviours
{
    public class Enemy : MonoBehaviour
    {
        public float Health = 20, Defence = 2;
        private bool _isAttacking;
        private NetworkedMonoObject _tag;

        public void Update()
        {
            if (_tag == null) _tag = GetComponent<NetworkedMonoObject>();

            if (_tag.IsMine) Chase();

            Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
            if (Vector3.Distance(transform.position, head) > 1.6f)
            {
                _isAttacking = false;
            }
            else if (!_isAttacking)
            {
                _isAttacking = true;
                GetComponent<AudioSource>().Play();

                Rigidbody PlayerRigidbody = GorillaLocomotion.GTPlayer.Instance.GetComponent<Rigidbody>();
                PlayerRigidbody.AddExplosionForce(1500f * 6f * Mathf.Sqrt(PlayerRigidbody.mass), transform.position, 7.5f + 6f / 1.25f);
            }
        }

        private void Chase()
        {
            Vector3 target = VRRigCache.ActiveRigs
                .Where(rig => rig != null && !rig.isLocal)
                .Select(rig => rig.headMesh.transform.position)
                .Append(GorillaTagger.Instance.headCollider.transform.position)
                .OrderBy(head => (head - transform.position).sqrMagnitude)
                .First();

            transform.LookAt(target);
            if (Vector3.Distance(transform.position, target) > 1.5f)
                transform.position = Vector3.MoveTowards(transform.position, target, 4 * Time.deltaTime);
        }

        public void Damage(float damage, float criticalChance, float criticalMultiplier)
        {
            float dealt = Random.Range(1, 100) < criticalChance
                ? damage * criticalMultiplier + Random.Range(-2, 2)
                : damage + Random.Range(-4, 4);
            Health = Mathf.Max(0f, Health - dealt / Defence);

            if (Health <= 0) SandboxNetworking.Delete(_tag);
            else SandboxNetworking.SendState(_tag);
        }
    }
}
