using MonoSandbox;
using MonoSandbox.Behaviours;
using MonoSandbox.Networking;
using UnityEngine;

public class ThrusterManager : TargetTool
{
    public float multiplier = 4f;
    public GameObject ThrusterModel, ThrustParticles;

    public void Awake() => SandboxObjects.RegisterFactory("Thruster", (point, normal, args) => CreateThruster(args));

    protected override GameObject CreateCursor()
    {
        GameObject model = Instantiate(ThrusterModel);
        model.transform.localScale = new Vector3(10f, 10f, 10f);
        return model;
    }

    protected override void Use(NetworkedMonoObject target, int part, RaycastHit hit)
    {
        Transform body = target.Parts[part].Transform;
        SandboxNetworking.TakeOwnership(target);
        SandboxNetworking.Spawn("Thruster", hit.point, hit.normal,
            target.Id, part, body.InverseTransformPoint(hit.point), Quaternion.Inverse(body.rotation) * Quaternion.LookRotation(-hit.normal));
    }

    private GameObject CreateThruster(object[] args)
    {
        if (!SandboxObjects.TryGetPart(args[0], args[1], out _, out NetworkedMonoObject.Part part)) return null;

        GameObject thruster = Instantiate(ThrusterModel);
        thruster.name = "Thruster MonoObject";
        thruster.transform.localScale = new Vector3(10f, 10f, 10f);
        thruster.transform.SetPositionAndRotation(part.Transform.TransformPoint((Vector3)args[2]), part.Transform.rotation * (Quaternion)args[3]);
        thruster.transform.SetParent(part.Transform, true);
        thruster.GetComponent<Renderer>().material.color = Color.black;

        ThrusterControls control = thruster.AddComponent<ThrusterControls>();
        control.rb = part.Body;
        control.multiplier = multiplier;
        control.particle = Instantiate(ThrustParticles);
        return thruster;
    }
}

public class ThrusterControls : MonoBehaviour
{
    public Rigidbody rb;
    public GameObject particle;
    public float multiplier = 4;

    private NetworkedMonoObject net;

    void Start()
    {
        net = GetComponent<NetworkedMonoObject>();
        particle.transform.SetParent(transform, false);
        particle.transform.localEulerAngles = new Vector3(180, 0, 0);
        particle.transform.localPosition = new Vector3(0, 0, -0.014f);
        particle.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
    }

    void Update()
    {
        bool local = net.Creator == SandboxNet.LocalActor;
        if (local ? InputHandling.RightGrip > 0.3f : RemotePlayers.IsThrusting(net.Creator))
        {
            if (!particle.GetComponent<AudioSource>().isPlaying)
            {
                particle.GetComponent<ParticleSystem>().Play(true);
                particle.GetComponent<AudioSource>().Play();
            }

            if (local) HapticManager.Haptic(HapticManager.HapticType.Constant);
            if (rb != null) rb.AddForceAtPosition(transform.forward * 10 * multiplier, transform.position);
        }
        else if (particle.GetComponent<ParticleSystem>().isPlaying)
        {
            particle.GetComponent<ParticleSystem>().Stop(true);
            particle.GetComponent<AudioSource>().Stop();
        }
    }
}
