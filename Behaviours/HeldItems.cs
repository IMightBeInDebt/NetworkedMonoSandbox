using MonoSandbox.Networking;
using TungTung;
using UnityEngine;

namespace MonoSandbox.Behaviours
{
    public static class HeldItems
    {
        public const int None = -1, ToolGun = 6, Hammer = 8, Grenade = 9, PhysGun = 10;
        private const float PhysGunSize = 2f;

        public static readonly GameObject[] Models = new GameObject[11];
        public static Texture2D PhysGunIdle, PhysGunActive;

        private static Material idleMaterial, activeMaterial;
        private static MyGradient gradient;

        public static GameObject Create(int item, Transform hand)
        {
            GameObject held = Object.Instantiate(Models[item], hand, false);
            Transform t = held.transform;
            t.localEulerAngles = new Vector3(0f, 90f, -90f);
            t.localPosition = new Vector3(-0.02f, 0f, 0.035f);

            switch (item)
            {
                case 2: // Melon Cannon
                    t.localPosition = new Vector3(-0.025f, 0.25f, -0.1f);
                    break;
                case 5: // Banana Gun
                    t.localEulerAngles = new Vector3(0f, 0f, 180f);
                    t.localScale = new Vector3(45, 45, 45);
                    t.localPosition = new Vector3(-0.04f, 0.085f, -0.055f);
                    break;
                case ToolGun:
                    t.localScale = Vector3.one;
                    t.localPosition = new Vector3(-0.03f, 0.02f, 0.035f);
                    break;
                case 7: // Rifle
                    t.localPosition = new Vector3(-0.02f, 0.048f, 0.021f);
                    break;
                case Hammer:
                    t.localScale = new Vector3(-1, 1, 1);
                    t.localPosition = new Vector3(-0.03f, 0.02f, 0.035f);
                    break;
                case Grenade:
                    t.localEulerAngles = new Vector3(152.336f, 84.623f, -101.461f);
                    t.localScale = new Vector3(-1, 1, 1) * 1.1f;
                    t.localPosition = new Vector3(-0.028f, 0.0138f, 0.0027f);
                    break;
                case PhysGun:
                    t.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
                    t.localScale *= PhysGunSize;
                    t.localPosition = new Vector3(-0.02f, 0f, 0.035f) - t.localRotation * new Vector3(-0.11f, 0.035f, 0.575f) * PhysGunSize;
                    held.AddComponent<PhysGunBeam>();
                    SetPhysGunActive(held, false);
                    break;
            }

            if (item < Hammer)
            {
                SineGunAnimation recoil = held.AddComponent<SineGunAnimation>();
                recoil.Efficiency = item switch { 0 => 1.5f, 2 => 1.8f, 5 => 1.5f, ToolGun => 0.5f, 7 => 1.2f, _ => 1.3f };
                recoil.UseX = item == 5;
            }
            return held;
        }

        public static void PlayUse(GameObject held)
        {
            if (held.TryGetComponent(out AudioSource audio)) audio.PlayOneShot(audio.clip);
            ParticleSystem flash = held.GetComponentInChildren<ParticleSystem>();
            if (flash != null) flash.Play();
            if (held.TryGetComponent(out SineGunAnimation recoil)) recoil.Play();
        }

        public static void SetPhysGunActive(GameObject held, bool active)
        {
            if (idleMaterial == null)
            {
                idleMaterial = TungFactory.CreateMaterial("PhysGunIdle", PhysGunIdle);
                activeMaterial = TungFactory.CreateMaterial("PhysGunActive", PhysGunActive);
            }
            held.GetComponentInChildren<Renderer>().sharedMaterial = active ? activeMaterial : idleMaterial;
        }

        public static Color ToolColor(float position)
        {
            if (gradient == null)
            {
                gradient = new MyGradient();
                gradient.AddKey(0f, Color.red);
                gradient.AddKey(1f, Color.Lerp(Color.red, Color.yellow, 0.5f));
                gradient.AddKey(2f, Color.yellow);
                gradient.AddKey(3f, Color.green);
                gradient.AddKey(4f, Color.blue);
                gradient.AddKey(5f, Color.magenta);
                gradient.AddKey(6f, Color.white);
                gradient.AddKey(7f, Color.black);
            }
            return gradient.Evaluate(position);
        }

        public static void SetToolColor(GameObject held, float position) =>
            held.transform.GetChild(0).GetComponent<Renderer>().material.color = ToolColor(position);
    }
}
