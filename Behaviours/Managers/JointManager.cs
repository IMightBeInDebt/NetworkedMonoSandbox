using MonoSandbox;
using MonoSandbox.Behaviours;
using MonoSandbox.Networking;
using System;
using UnityEngine;

public abstract class JoinTool : TargetTool
{
    private NetworkedMonoObject first;
    private int firstPart;

    protected override void Use(NetworkedMonoObject target, int part, RaycastHit hit)
    {
        if (first == null)
        {
            first = target;
            firstPart = part;
            return;
        }

        if (first != target || firstPart != part)
        {
            SandboxNetworking.TakeOwnership(first);
            SandboxNetworking.TakeOwnership(target);
            Join(first, firstPart, target, part);
        }
        first = null;
    }

    protected abstract void Join(NetworkedMonoObject a, int partA, NetworkedMonoObject b, int partB);

    protected static void Link(NetworkedMonoObject a, NetworkedMonoObject b)
    {
        if (a == b) return;
        a.Links.Add(b);
        b.Links.Add(a);
    }

    public static LineRenderer AddLine(GameObject obj, GameObject from, GameObject to)
    {
        LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
        lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        lineRenderer.startColor = Color.white;
        lineRenderer.endColor = Color.white;
        lineRenderer.startWidth = 0.012f;
        lineRenderer.endWidth = 0.012f;
        lineRenderer.positionCount = 2;

        SpringLine line = obj.AddComponent<SpringLine>();
        line.lineRenderer = lineRenderer;
        line.pointone = from;
        line.pointtwo = to;
        return lineRenderer;
    }
}

public class SpringManager : JoinTool
{
    public void Awake() => SandboxObjects.RegisterFactory("Spring", (point, normal, args) => CreateSpring(args));

    protected override void Join(NetworkedMonoObject a, int partA, NetworkedMonoObject b, int partB)
    {
        Transform from = a.Parts[partA].Transform, to = b.Parts[partB].Transform;
        foreach (Transform child in from)
            if (child.name.Contains("MSJoint")) return;

        SandboxNetworking.Spawn("Spring", from.position, Vector3.up, a.Id, partA, b.Id, partB, Vector3.Distance(from.position, to.position) - 1f);
    }

    private static GameObject CreateSpring(object[] args)
    {
        if (!SandboxObjects.TryGetPart(args[0], args[1], out var tagA, out var a)) return null;
        if (!SandboxObjects.TryGetPart(args[2], args[3], out var tagB, out var b)) return null;

        GameObject JointOBJ = new GameObject("MSJoint MonoObject");
        JointOBJ.transform.SetParent(a.Transform, false);
        JointOBJ.AddComponent<FixedJoint>().connectedBody = a.Body;

        SpringJoint joint = JointOBJ.AddComponent<SpringJoint>();
        joint.minDistance = (float)args[4];
        joint.damper = 30f;
        joint.spring = 10f;
        joint.massScale = 12f;
        joint.autoConfigureConnectedAnchor = false;
        joint.connectedBody = b.Body;

        AddLine(JointOBJ, JointOBJ, b.Transform.gameObject);
        Link(tagA, tagB);
        return JointOBJ;
    }
}

public class SpringLine : MonoBehaviour
{
    public GameObject pointone;
    public GameObject pointtwo;
    public LineRenderer lineRenderer;

    void LateUpdate()
    {
        if (pointone == null || pointtwo == null)
        {
            foreach (SpringJoint joint in GetComponents<SpringJoint>()) Destroy(joint);
            Destroy(lineRenderer);
            Destroy(this);
            return;
        }
        lineRenderer.SetPosition(0, pointone.transform.position);
        lineRenderer.SetPosition(1, pointtwo.transform.position);
    }
}

public class WeldManager : JoinTool
{
    public void Awake() => SandboxObjects.RegisterFactory("Weld", (point, normal, args) => CreateWeld(args));

    protected override void Join(NetworkedMonoObject a, int partA, NetworkedMonoObject b, int partB)
    {
        Rigidbody from = a.Parts[partA].Body, to = b.Parts[partB].Body;
        Quaternion toLocal = Quaternion.Inverse(from.rotation);
        SandboxNetworking.Spawn("Weld", from.position, Vector3.up, a.Id, partA, b.Id, partB,
            toLocal * (to.position - from.position), toLocal * to.rotation);
    }

    private static GameObject CreateWeld(object[] args)
    {
        if (!SandboxObjects.TryGetPart(args[0], args[1], out var tagA, out var a)) return null;
        if (!SandboxObjects.TryGetPart(args[2], args[3], out var tagB, out var b)) return null;

        GameObject obj = new GameObject("MSWeld");
        obj.transform.SetParent(a.Transform, false);

        Vector3 position = b.Transform.position;
        Quaternion rotation = b.Transform.rotation;
        b.Transform.SetPositionAndRotation(a.Transform.position + a.Transform.rotation * (Vector3)args[4], a.Transform.rotation * (Quaternion)args[5]);
        Physics.SyncTransforms();
        FixedJoint joint = a.Transform.gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = b.Body;
        b.Transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();

        Weld weld = obj.AddComponent<Weld>();
        weld.Joint = joint;
        weld.Other = b.Body;
        Link(tagA, tagB);
        return obj;
    }
}

public class Weld : MonoBehaviour
{
    public FixedJoint Joint;
    public Rigidbody Other;

    private void Update()
    {
        if (Other == null) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Joint != null) Destroy(Joint);
    }
}

public class BalloonManager : TargetTool
{
    public float balloonPower = 2f;
    public GameObject Balloon;

    public void Awake() => SandboxObjects.RegisterFactory("Balloon", (point, normal, args) => CreateBalloon(args));

    protected override void Use(NetworkedMonoObject target, int part, RaycastHit hit)
    {
        SandboxNetworking.TakeOwnership(target);
        Vector3 position = hit.point + Vector3.up * 0.3f + Vector3.forward / 3f;
        SandboxNetworking.Spawn("Balloon", position, Vector3.up, target.Id, part, target.Parts[part].Transform.InverseTransformPoint(position));
    }

    private GameObject CreateBalloon(object[] args)
    {
        if (!SandboxObjects.TryGetPart(args[0], args[1], out var target, out var part)) return null;

        GameObject BalloonOBJ = Instantiate(Balloon);
        BalloonOBJ.layer = 8;
        BalloonOBJ.name = "Balloon MonoObject";
        BalloonOBJ.transform.SetParent(RefCache.SandboxContainer.transform, false);
        BalloonOBJ.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
        BalloonOBJ.transform.position = part.Transform.TransformPoint((Vector3)args[2]);

        BalloonOBJ.AddComponent<Balloon>().power = balloonPower;
        JoinTool.AddLine(BalloonOBJ, BalloonOBJ.transform.GetChild(0).gameObject, part.Transform.gameObject);
        SpringJoint joint = BalloonOBJ.AddComponent<SpringJoint>();
        joint.maxDistance = 0f;
        joint.spring = 20f;
        joint.damper = 10f;
        joint.connectedBody = part.Body;
        BalloonOBJ.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;

        BalloonOBJ.AddComponent<BalloonLink>().Target = target;
        return BalloonOBJ;
    }
}

public class BalloonLink : MonoBehaviour
{
    public NetworkedMonoObject Target;

    private void Start()
    {
        NetworkedMonoObject balloon = GetComponent<NetworkedMonoObject>();
        if (Target == null) return;
        Target.Links.Add(balloon);
        balloon.Links.Add(Target);
    }
}

public class Balloon : MonoBehaviour
{
    public float power;
    public float maxSpeed;

    void Start()
    {
        maxSpeed = Mathf.Clamp(0.2f + power * 0.4f, -5, 5);
    }

    private void FixedUpdate()
    {
        if (gameObject.GetComponent<Rigidbody>().isKinematic) return;

        Vector3 newVelocity = gameObject.GetComponent<Rigidbody>().velocity.normalized;
        newVelocity *= maxSpeed;
        gameObject.GetComponent<Rigidbody>().velocity = newVelocity;
        gameObject.GetComponent<Rigidbody>().AddForce(0, -Physics.gravity.y + (float)Math.Pow(3, 4) + power, 0);
    }
}

public class BoneSphere : MonoBehaviour
{
    [Header("Bones")]
    public GameObject root = null;
    public GameObject x = null;
    public GameObject x2 = null;
    public GameObject y = null;
    public GameObject y2 = null;
    public GameObject z = null;
    public GameObject z2 = null;
    [Header("Spring Joint Settings")]
    [Tooltip("Strength of spring")]
    public float Spring = 800f;
    [Tooltip("Higher the value the faster the spring oscillation stops")]
    public float Damper = 0.2f;
    [Header("Other Settings")]
    public Softbody.ColliderShape Shape = Softbody.ColliderShape.Sphere;
    public float ColliderSize = 0.002f;
    public float RigidbodyMass = 0.5f;
    public bool ViewLines = true;

    private void Start()
    {
        root = transform.GetChild(0).GetChild(0).gameObject;
        x = transform.GetChild(0).GetChild(1).gameObject;
        x2 = transform.GetChild(0).GetChild(2).gameObject;
        y = transform.GetChild(0).GetChild(3).gameObject;
        y2 = transform.GetChild(0).GetChild(4).gameObject;
        z = transform.GetChild(0).GetChild(5).gameObject;
        z2 = transform.GetChild(0).GetChild(6).gameObject;
        Softbody.Init(Shape, ColliderSize, RigidbodyMass, Spring, Damper, RigidbodyConstraints.FreezeRotation);

        Softbody.AddCollider(ref root, Softbody.ColliderShape.Sphere, 0.005f, 10f);
        Softbody.AddCollider(ref x);
        Softbody.AddCollider(ref x2);
        Softbody.AddCollider(ref y);
        Softbody.AddCollider(ref y2);
        Softbody.AddCollider(ref z);
        Softbody.AddCollider(ref z2);

        Softbody.AddSpring(ref x, ref root);
        Softbody.AddSpring(ref x2, ref root);
        Softbody.AddSpring(ref y, ref root);
        Softbody.AddSpring(ref y2, ref root);
        Softbody.AddSpring(ref z, ref root);
        Softbody.AddSpring(ref z2, ref root);
    }
}

public static class Softbody
{
    #region --- helpers ---
    public enum ColliderShape
    {
        Box,
        Sphere,
    }
    #endregion

    public static ColliderShape Shape;
    public static float ColliderSize;
    public static float RigidbodyMass;
    public static float Spring;
    public static float Damper;
    public static RigidbodyConstraints Constraints;

    public static void Init(ColliderShape shape, float collidersize, float rigidbodymass, float spring, float damper, RigidbodyConstraints constraints)
    {
        Shape = shape;
        ColliderSize = collidersize;
        RigidbodyMass = rigidbodymass;
        Spring = spring;
        Damper = damper;
        Constraints = constraints;
    }
    public static Rigidbody AddCollider(ref GameObject go)
    {
        return AddCollider(ref go, Shape, ColliderSize, RigidbodyMass);
    }
    public static SpringJoint AddSpring(ref GameObject go1, ref GameObject go2)
    {
        SpringJoint sp = AddSpring(ref go1, ref go2, Spring, Damper);
        return sp;
    }

    public static Rigidbody AddCollider(ref GameObject go, ColliderShape shape, float size, float mass)
    {
        switch (shape)
        {
            case ColliderShape.Box:
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(size, size, size);
                break;
            case ColliderShape.Sphere:
                SphereCollider sc = go.AddComponent<SphereCollider>();
                sc.radius = size;
                break;
        }

        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.drag = 0f;
        rb.angularDrag = 10f;
        rb.constraints = Constraints;
        return rb;
    }
    public static SpringJoint AddSpring(ref GameObject go1, ref GameObject go2, float spring, float damper)
    {
        SpringJoint sp = go1.AddComponent<SpringJoint>();
        sp.connectedBody = go2.GetComponent<Rigidbody>();
        sp.spring = spring;
        sp.damper = damper;
        return sp;
    }
}

