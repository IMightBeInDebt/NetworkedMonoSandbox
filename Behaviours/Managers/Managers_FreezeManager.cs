using MonoSandbox.Behaviours;
using MonoSandbox.Networking;
using UnityEngine;

public class FreezeManager : TargetTool
{
    protected override void Use(NetworkedMonoObject target, int part, RaycastHit hit)
    {
        target.SetFrozen(part, !target.Parts[part].Frozen);
        SandboxNetworking.SendState(target);
    }
}

public class GravityManager : TargetTool
{
    protected override void Use(NetworkedMonoObject target, int part, RaycastHit hit)
    {
        target.SetGravity(part, !target.Parts[part].Gravity);
        SandboxNetworking.SendState(target);
    }
}
