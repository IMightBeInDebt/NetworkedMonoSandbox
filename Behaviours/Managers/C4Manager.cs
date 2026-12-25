using MonoSandbox;
using MonoSandbox.Behaviours;
using MonoSandbox.Behaviours.Managers;
using MonoSandbox.Networking;
using UnityEngine;

public class C4Manager : MonoBehaviour
{
    public bool canPlace, editMode, IsMine;
    public float multiplier = 4;

    public GameObject Explosive, C4Model, Mine, ExplodeModel;

    private bool _isMine;

    public void Awake() => SandboxObjects.RegisterFactory("Explosive", (point, normal, args) => CreateExplosive(point, normal, (bool)args[0]));

    public void DrawCursor()
    {
        if (Explosive != null) Destroy(Explosive);
        _isMine = IsMine;
        Explosive = Instantiate(IsMine ? Mine : C4Model);
        Explosive.transform.localScale = IsMine ? Vector3.one : Vector3.one * 1.4f;

        Explosive.GetComponent<Renderer>().material = new Material(RefCache.Selection);
        Destroy(Explosive.GetComponent<Collider>());
    }

    public void Update()
    {
        if (!editMode)
        {
            if (Explosive != null) Destroy(Explosive);
            return;
        }
        if (Explosive == null || IsMine != _isMine) DrawCursor();
        if (!RefCache.HitExists) return;

        RaycastHit hitInfo = RefCache.Hit;
        Explosive.transform.position = hitInfo.point;
        if (IsMine) Explosive.transform.up = hitInfo.normal;
        else Explosive.transform.forward = hitInfo.normal;
        Explosive.GetComponent<Renderer>().material.color = ThemeManager.CursorColor;

        if (!InputHandling.RightPrimary) canPlace = true;
        else if (canPlace)
        {
            canPlace = false;
            SandboxNetworking.Spawn("Explosive", hitInfo.point, hitInfo.normal, IsMine);
            HapticManager.Haptic(HapticManager.HapticType.Create);
        }
    }

    private GameObject CreateExplosive(Vector3 point, Vector3 normal, bool isMine)
    {
        GameObject C4 = Instantiate(isMine ? Mine : C4Model);
        C4.transform.SetParent(RefCache.SandboxContainer.transform, false);
        C4.transform.position = point;
        if (isMine)
        {
            C4.transform.up = normal;
            C4.transform.localScale = Vector3.one;

            MineDetonate mineDet = C4.AddComponent<MineDetonate>();
            mineDet.Explosion = ExplodeModel;
            mineDet.Multiplier = multiplier;
        }
        else
        {
            Destroy(C4.GetComponent<MeshCollider>());
            C4.AddComponent<BoxCollider>();
            C4.transform.forward = normal;
            C4.transform.localScale = Vector3.one * 1.4f;

            BombDetonate bombDet = C4.AddComponent<BombDetonate>();
            bombDet.ExplosionOBJ = ExplodeModel;
            bombDet.multiplier = multiplier;
        }
        return C4;
    }
}

public class MineDetonate : Detonator
{
    public float Multiplier = 4, Radius = 10f;
    public GameObject Explosion;

    public void OnCollisionEnter(Collision collision)
    {
        if (collision.collider != null && collision.collider.attachedRigidbody != null) Explode();
    }

    protected override void OnExplode()
    {
        AudioSource click = transform.GetChild(0).GetComponent<AudioSource>();
        click.Play();
        Invoke(nameof(BlowUp), click.clip.length * 0.75f);
    }

    private void BlowUp()
    {
        ShowExplosion(Explosion, 0.1f);
        Blast(transform.position, Radius, 2500f * Multiplier, 2500f * Multiplier, 5 + (0.75f * Multiplier));
    }
}

public class BombDetonate : Detonator
{
    public float multiplier = 4;
    public float Radius = 10f;
    public GameObject ExplosionOBJ;

    void Update()
    {
        if (InputHandling.RightSecondary && Tag.Creator == SandboxNet.LocalActor) Explode();
    }

    protected override void OnExplode()
    {
        ShowExplosion(ExplosionOBJ, 0.1f);
        Blast(transform.position, Radius, 1500f * multiplier, 1500f * multiplier, 5 + (0.75f * multiplier));
    }
}
