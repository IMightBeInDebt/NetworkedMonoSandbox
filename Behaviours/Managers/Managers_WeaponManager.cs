using System.Collections.Generic;
using GorillaLocomotion;
using MonoSandbox;
using MonoSandbox.Behaviours;
using MonoSandbox.Networking;
using UnityEngine;

public class WeaponManager : MonoBehaviour
{
    private struct Gun
    {
        public float Cooldown, Recoil, Force, Radius, HitSize;
    }

    private const int MelonCannon = 2, LaserGun = 4, BananaGun = 5;

    private static readonly Gun[] Guns =
    {
        new Gun { Cooldown = 0.5f, Force = 600f, Radius = 3f, HitSize = 0.6f },                   // Revolver
        new Gun { Cooldown = 0.75f, Recoil = 2200f, Force = 900f, Radius = 4f, HitSize = 0.8f },  // Shotgun
        new Gun { Cooldown = 1.25f },                                                             // Melon Cannon
        new Gun { Cooldown = 1.25f, Recoil = 4500f, Force = 1000f, Radius = 4f, HitSize = 0.8f }, // Sniper
        new Gun { Cooldown = 1.25f, Recoil = 4500f },                                             // Laser Gun
        new Gun { Cooldown = 0.5f, Force = 650f, Radius = 3f, HitSize = 0.6f },                   // Banana Gun
        new Gun { Cooldown = 0.5f },                                                              // Tool Gun
        new Gun { Cooldown = 0.75f, Recoil = 2200f, Force = 900f, Radius = 4f, HitSize = 0.8f },  // Rifle
    };

    public static WeaponManager Instance;

    public float weaponForce = 4f;
    private readonly float weaponMult = 2f;

    public bool editMode;
    public int currentWeapon;
    public GameObject MelonModel, MelonExplodeModel, HitPointParticle, LaserExplode;
    public GameObject HeldWeapon;

    public float ColorPosition { get; private set; }

    private int holdingWeapon = HeldItems.None;
    private bool canFire = true;
    private float lastShot;

    private void Awake()
    {
        Instance = this;
        SandboxObjects.RegisterFactory("Melon", (point, normal, args) => CreateMelon(point, normal));
    }

    void Update()
    {
        if (!editMode)
        {
            if (HeldWeapon != null) Destroy(HeldWeapon);
            holdingWeapon = HeldItems.None;
            return;
        }

        if (holdingWeapon != currentWeapon || HeldWeapon == null)
        {
            if (HeldWeapon != null) Destroy(HeldWeapon);
            HeldWeapon = HeldItems.Create(currentWeapon, RefCache.RHand.transform);
            holdingWeapon = currentWeapon;
            if (holdingWeapon == HeldItems.ToolGun) HeldItems.SetToolColor(HeldWeapon, ColorPosition);
        }

        if (InputHandling.RightTrigger <= 0.5f) canFire = true;
        else if (canFire && Time.time > lastShot + Guns[holdingWeapon].Cooldown)
        {
            canFire = false;
            lastShot = Time.time;
            Fire();
        }

        if (holdingWeapon == HeldItems.ToolGun && InputHandling.RightPrimary != InputHandling.RightSecondary)
        {
            float direction = InputHandling.RightPrimary ? 1f : -1f;
            ColorPosition = Mathf.Clamp(ColorPosition + direction * Time.deltaTime * 1.8f, 0f, 7f);
            HeldItems.SetToolColor(HeldWeapon, ColorPosition);
        }
    }

    private void Fire()
    {
        HeldItems.PlayUse(HeldWeapon);
        HapticManager.Haptic(HapticManager.HapticType.Use);

        if (holdingWeapon == MelonCannon)
        {
            SandboxNetworking.Spawn("Melon", HeldWeapon.transform.GetChild(1).position, RefCache.RHand.transform.up);
            SendShot(holdingWeapon, Vector3.zero, Vector3.zero, null, -1);
            return;
        }

        Transform muzzle = HeldWeapon.transform.GetChild(holdingWeapon == HeldItems.ToolGun ? 6 : 0);
        Vector3 direction = holdingWeapon switch
        {
            BananaGun => -muzzle.up,
            HeldItems.ToolGun => -muzzle.right,
            _ => muzzle.forward,
        };

        float recoil = Guns[holdingWeapon].Recoil;
        if (recoil > 0f) GTPlayer.Instance.GetComponent<Rigidbody>().AddForce(-direction * weaponForce * recoil);

        if (!Physics.Raycast(muzzle.position, direction, out RaycastHit hit, 1000, GTPlayer.Instance.locomotionEnabledLayers))
        {
            SendShot(holdingWeapon, Vector3.zero, Vector3.zero, null, -1);
            return;
        }

        NetworkedMonoObject target = hit.transform.GetComponentInParent<NetworkedMonoObject>();
        SendShot(holdingWeapon, hit.point, hit.normal, target, target != null ? target.IndexOf(hit.rigidbody) : -1);

        if (holdingWeapon == HeldItems.ToolGun)
        {
            if (target == null) return;
            target.SetPaint(HeldItems.ToolColor(ColorPosition));
            SandboxNetworking.SendState(target);
            return;
        }

        ShowImpact(holdingWeapon, hit.point, hit.normal, hit.rigidbody);
        if (hit.transform.TryGetComponent(out Detonator detonator)) detonator.Explode();
    }

    public static void SendShot(int item, Vector3 point, Vector3 normal, NetworkedMonoObject target, int part) =>
        SandboxNet.Raise(SandboxEventCode.Shot, new object[] { item, point, normal, target != null ? target.Id : -1, part });

    public void PlayRemoteShot(int actor, int item, Vector3 point, Vector3 normal, int targetId, int part)
    {
        GameObject held = RemotePlayers.HeldBy(actor, item);
        if (held != null) HeldItems.PlayUse(held);
        if (normal == Vector3.zero || item < 0 || item >= Guns.Length || item == MelonCannon || item == HeldItems.ToolGun) return;

        SandboxObjects.TryGetPart(targetId, part, out _, out NetworkedMonoObject.Part target);
        ShowImpact(item, point, normal, target?.Body);
    }

    private void ShowImpact(int weapon, Vector3 point, Vector3 normal, Rigidbody target)
    {
        if (weapon == LaserGun)
        {
            GameObject explosion = Instantiate(LaserExplode, point, Quaternion.identity);
            explosion.transform.localScale = new Vector3(0.15f, 0.15f, 0.15f);
            Destroy(explosion, 3);
            Detonator.Blast(point, 24f, 2500f * 4f, 2500f * 4f, 5 + (0.75f * 4f));
            return;
        }

        Gun gun = Guns[weapon];
        GameObject hitPoint = Instantiate(HitPointParticle);
        hitPoint.transform.position = point;
        hitPoint.transform.forward = normal;
        hitPoint.transform.localScale = Vector3.one * gun.HitSize;
        Destroy(hitPoint, 3);

        if (target != null) target.AddExplosionForce(gun.Force * weaponForce * weaponMult, point, gun.Radius);
    }

    private GameObject CreateMelon(Vector3 position, Vector3 direction)
    {
        GameObject melon = Instantiate(MelonModel);
        melon.transform.SetParent(RefCache.SandboxContainer.transform, false);
        melon.transform.position = position;
        Rigidbody body = melon.GetComponent<Rigidbody>();
        body.AddForce(direction * 2500f);
        body.angularVelocity = direction * 100f;
        melon.AddComponent<Bullet>().melonExplode = MelonExplodeModel;
        return melon;
    }
}

public class Bullet : Detonator
{
    public GameObject melonExplode;

    void OnCollisionEnter(Collision other)
    {
        if (Tag == null || !Tag.IsMine || Tag.Dead) return;
        if (other.transform.TryGetComponent(out Enemy enemy)) enemy.Damage(2f, 5f, 3f);
        Explode();
    }

    protected override void OnExplode()
    {
        gameObject.SetActive(false);
        GameObject pieces = Instantiate(melonExplode);
        pieces.transform.position = transform.position;
        foreach (Transform child in pieces.transform)
        {
            child.GetComponent<Rigidbody>().linearVelocity = (child.position - transform.position) * 50f;
            child.gameObject.AddComponent<SineScaleOut>().Delay = 2f;
        }
        Destroy(pieces, 4.5f);
        Destroy(gameObject, 4.5f);
    }
}

public class HammerManager : MonoBehaviour
{
    public bool editMode;
    private float lastTime;

    private GameObject holdable, point;
    private AudioSource _hammerSource;
    private GorillaVelocityEstimator _velEstimator;

    public void Update()
    {
        if (!editMode)
        {
            if (holdable != null) Destroy(holdable);
            return;
        }

        if (holdable == null)
        {
            holdable = HeldItems.Create(HeldItems.Hammer, RefCache.RHand.transform);
            point = holdable.transform.GetChild(0).gameObject;
            _hammerSource = holdable.GetComponent<AudioSource>();
            _velEstimator = point.AddComponent<GorillaVelocityEstimator>();
            return;
        }

        float speed = _velEstimator.angularVelocity.magnitude;
        if (Time.time < lastTime + 0.25f || speed < 4f) return;

        var alreadyHit = new HashSet<Rigidbody>();
        foreach (Collider collider in Physics.OverlapSphere(point.transform.position, 0.07f))
        {
            Rigidbody rb = collider.attachedRigidbody;
            NetworkedMonoObject target = rb != null ? rb.GetComponentInParent<NetworkedMonoObject>() : null;
            if (target == null || !alreadyHit.Add(rb)) continue;

            SandboxNetworking.TakeOwnership(target);
            rb.AddExplosionForce(1800 * Mathf.Clamp(speed * 1.8f, 1.25f, 3f), Vector3.Lerp(collider.transform.position, holdable.transform.position, 0.4f), 10f);
            if (rb.TryGetComponent(out Detonator detonator)) detonator.Explode();
        }
        if (alreadyHit.Count == 0) return;

        lastTime = Time.time;
        HapticManager.Haptic(HapticManager.HapticType.Use);
        _hammerSource.pitch = Mathf.Clamp(speed / 20f, 0.9f, 1f);
        _hammerSource.Play();
        WeaponManager.SendShot(HeldItems.Hammer, Vector3.zero, Vector3.zero, null, -1);
    }
}

public class GrenadeManager : MonoBehaviour
{
    private const float FuseTime = 5f, Cooldown = 3f;

    public bool editMode;
    public GameObject Explode;

    public bool Holding => Holdable != null;

    private GameObject Holdable;
    private GorillaVelocityEstimator _velEstimator;
    private bool armed;
    private float explodesAt, readyAt;

    public void Awake() => SandboxObjects.RegisterFactory("Grenade", (point, normal, args) =>
        CreateGrenade(point, (Quaternion)args[0], (Vector3)args[1], (Vector3)args[2], (float)args[3]));

    public void Update()
    {
        if (!editMode)
        {
            if (Holdable != null) Destroy(Holdable);
            armed = false;
            return;
        }

        if (Holdable == null)
        {
            armed = false;
            if (Time.time < readyAt) return;
            Holdable = HeldItems.Create(HeldItems.Grenade, RefCache.RHand.transform);
            _velEstimator = Holdable.AddComponent<GorillaVelocityEstimator>();
            return;
        }

        float grip = InputHandling.RightGrip;
        if (!armed && grip > 0.66f)
        {
            armed = true;
            explodesAt = Time.time + FuseTime;
            DropRing();
        }
        else if (armed && (grip < 0.3f || Time.time >= explodesAt))
        {
            float fuse = Mathf.Max(0f, explodesAt - Time.time);
            SandboxNetworking.Spawn("Grenade", Holdable.transform.position, Vector3.up, Holdable.transform.rotation,
                _velEstimator.linearVelocity * 1.6f, _velEstimator.angularVelocity, fuse);
            Destroy(Holdable);
            Holdable = null;
            readyAt = Time.time + fuse + Cooldown;
        }
    }

    private void DropRing()
    {
        GameObject ring = Holdable.transform.GetChild(0).gameObject;
        ring.transform.SetParent(null, true);
        ring.GetComponent<AudioSource>().Play();
        Rigidbody rb = ring.AddComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearVelocity = _velEstimator.linearVelocity + GorillaLocomotion.GTPlayer.Instance.bodyCollider.attachedRigidbody.linearVelocity;
        Destroy(ring, 10f);
    }

    private GameObject CreateGrenade(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin, float fuse)
    {
        GameObject grenade = Instantiate(HeldItems.Models[HeldItems.Grenade]);
        Destroy(grenade.transform.GetChild(0).gameObject);
        grenade.transform.SetParent(RefCache.SandboxContainer.transform, false);
        grenade.transform.SetPositionAndRotation(position, rotation);
        grenade.transform.localScale = new Vector3(-1, 1, 1) * 1.1f;

        Rigidbody rb = grenade.AddComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = velocity;
        rb.angularVelocity = spin;

        GrenadeDetonate detonate = grenade.AddComponent<GrenadeDetonate>();
        detonate.Explosion = Explode;
        detonate.Fuse = fuse;
        return grenade;
    }
}

public class GrenadeDetonate : Detonator
{
    public GameObject Explosion;
    public float Fuse;

    private void Update()
    {
        Fuse -= Time.deltaTime;
        if (Fuse <= 0f && Tag.IsMine) Explode();
    }

    protected override void OnExplode()
    {
        ShowExplosion(Explosion, 0.11f);
        Blast(transform.position, 10f, 1500f * 5, 2500f * 5, 5 + (0.75f * 5f));
    }
}

public class PhysGunManager : MonoBehaviour
{
    public bool editMode;

    public bool Grabbing => grabbed != null;

    private GameObject gun, cursor;
    private Rigidbody anchor;
    private FixedJoint joint;
    private NetworkedMonoObject grabbed;
    private int grabbedPart = -1;
    private Vector3 grabPoint;
    private bool canFreeze, canGrab;

    void Update()
    {
        if (!editMode)
        {
            Release();
            if (gun != null) Destroy(gun);
            if (cursor != null) Destroy(cursor);
            return;
        }

        if (gun == null) gun = HeldItems.Create(HeldItems.PhysGun, RefCache.RHand.transform);
        if (cursor == null)
        {
            cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cursor.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
            cursor.GetComponent<Renderer>().material = new Material(RefCache.Selection);
            Destroy(cursor.GetComponent<Collider>());
        }
        if (anchor == null)
        {
            anchor = new GameObject("PhysGunAnchor").AddComponent<Rigidbody>();
            anchor.isKinematic = true;
            anchor.transform.SetParent(RefCache.RHand.transform, false);
        }

        if (grabbedPart >= 0 && (grabbed == null || !grabbed.IsMine || grabbed.Dead)) Release();

        bool trigger = InputHandling.RightTrigger > 0.6f;
        Transform hand = RefCache.RHand.transform;
        bool hitExists = PhysGunBeam.Aim(hand, out RaycastHit hit);
        bool allowed = SandboxObjects.TryGetPointedAt(hit, out NetworkedMonoObject target, out int part);
        cursor.SetActive(!trigger && hitExists);
        cursor.transform.position = hit.point;
        cursor.GetComponent<Renderer>().material.color = allowed ? new Color(0f, 1f, 1f, 0.4509804f) : new Color(1f, 0f, 0f, 0.4509804f);

        PhysGunBeam beam = gun.GetComponent<PhysGunBeam>();
        if (!trigger)
        {
            Release();
            canGrab = true;
        }
        else if (grabbed == null && canGrab && allowed) Grab(target, part, hit.point);

        if (grabbed == null)
        {
            beam.PointAt(hand, hitExists, hit);
            return;
        }
        beam.Grabbing = true;
        beam.End = grabbed.Parts[grabbedPart].Transform.TransformPoint(grabPoint);

        if (!InputHandling.RightPrimary) canFreeze = true;
        else if (canFreeze)
        {
            canFreeze = false;
            grabbed.SetFrozen(grabbedPart, !grabbed.Parts[grabbedPart].Frozen);
            SandboxNetworking.SendState(grabbed);
        }

        float reel = InputHandling.RightJoystickAxisQuest.y;
        if (Mathf.Abs(reel) > 0.1f) anchor.transform.localPosition += Vector3.up * (reel * Time.deltaTime);
    }

    private void Grab(NetworkedMonoObject target, int part, Vector3 point)
    {
        canGrab = false;
        SandboxNetworking.TakeOwnership(target);
        target.Held = true;
        if (target.Parts[part].Frozen)
        {
            target.SetFrozen(part, false);
            SandboxNetworking.SendState(target);
        }

        grabbed = target;
        grabbedPart = part;
        grabPoint = target.Parts[part].Transform.InverseTransformPoint(point);
        joint = anchor.gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = target.Parts[part].Body;
        HeldItems.SetPhysGunActive(gun, true);
    }

    private void Release()
    {
        if (grabbedPart < 0) return;
        if (grabbed != null && grabbed.IsMine) grabbed.Throw();
        grabbed = null;
        grabbedPart = -1;
        if (joint != null) Destroy(joint);
        if (anchor != null) anchor.transform.localPosition = Vector3.zero;
        if (gun != null) HeldItems.SetPhysGunActive(gun, false);
    }
}
