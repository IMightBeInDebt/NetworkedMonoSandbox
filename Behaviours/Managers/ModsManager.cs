#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using GorillaLocomotion;
using MonoSandbox;
using MonoSandbox.Behaviours;
using MonoSandbox.Behaviours.Managers;
using MonoSandbox.Networking;
using Oculus.Platform;
using UnityEngine;

namespace Menu.Mods;

public class ModsManager
{
    public static List<VRRig> GetAllRigs(bool i = true)
    {
        return !i
            ? ((IEnumerable<VRRig>)VRRigCache.ActiveRigs).Where<VRRig>((Func<VRRig, bool>)(e => !e.isOfflineVRRig))
            .ToList<VRRig>()
            : ((IEnumerable<VRRig>)VRRigCache.ActiveRigs).ToList<VRRig>();
    }
    public static float FlySpeed
    {
        get => ActualFlySpeed * (GTPlayer.Instance.scale);
        set => ActualFlySpeed = value;
    }
    private static float RightPrimaryEnable = 0f;
    private static float LeftPrimaryEnable = 0f;
    public static float threshold = 0.35f;
    private static GameObject leftplat, rightplat, lefthandeffect, righthandeffect;
    private static bool clickedJoy = true;
    public static float acceleration = 0.17f;
    private Vector2 xzSteam;
    private float ySteam;
    private Vector2 xzQuest;
    private float yQuest;
    public static float ActualFlySpeed = 8f;
    public static float speedboost = 9.5f;
    public static bool antiMute;
    public static VRRig reportRig;

    public static void FixRig()
    {
        VRRig.LocalRig.enabled = true;
        GorillaTagger.Instance.offlineVRRig.headBodyOffset.x = 0.0f;
    }
    public static void FixRigHandRotation()
    {
        var player = GTPlayer.Instance;
        var rig = GorillaTagger.Instance.offlineVRRig;
        if (!player || !player.playerRigidBody || !rig) return;

        rig.leftHand.rigTarget.transform.rotation *= Quaternion.Euler(rig.leftHand.trackingRotationOffset);
        rig.rightHand.rigTarget.transform.rotation *= Quaternion.Euler(rig.rightHand.trackingRotationOffset);
    }

    public static void IronMonke()
    {
        Rigidbody rb = GorillaTagger.Instance.rigidbody;

        if (InputHandling.LeftGrip > 0.1f)
        {
            Vector3 leftForce = Mods.ModsManager.FlySpeed * -GorillaTagger.Instance.leftHandTransform.right;
            rb.AddForce(leftForce * Time.deltaTime, ForceMode.VelocityChange);

            float hapticStrength = GorillaTagger.Instance.tapHapticStrength / 50f * rb.linearVelocity.magnitude;
            GorillaTagger.Instance.StartVibration(true, hapticStrength, GorillaTagger.Instance.tapHapticDuration);
            VRRig.LocalRig.PlayHandTapLocal(115, true, 0.02f);
        }

        if (InputHandling.RightGrip > 0.1f)
        {
            Vector3 rightForce = Mods.ModsManager.FlySpeed * GorillaTagger.Instance.rightHandTransform.right;
            rb.AddForce(rightForce * Time.deltaTime, ForceMode.VelocityChange);

            float hapticStrength = GorillaTagger.Instance.tapHapticStrength / 50f * rb.linearVelocity.magnitude;
            GorillaTagger.Instance.StartVibration(false, hapticStrength, GorillaTagger.Instance.tapHapticDuration);
            VRRig.LocalRig.PlayHandTapLocal(115, false, 0.02f);
        }
    }
    
    public static void Fly()
    {
        Rigidbody attachedRigidbody = GTPlayer.Instance.bodyCollider.attachedRigidbody;
        attachedRigidbody.AddForce(-Physics.gravity * attachedRigidbody.mass * GTPlayer.Instance.scale);

        var xzQuest = InputHandling.LeftJoystickAxisQuest;
        var yQuest = InputHandling.RightJoystickAxisQuest.y;
        Vector3 vector3 = new Vector3(xzQuest.x, yQuest, xzQuest.y);

        Vector3 forward = GTPlayer.Instance.bodyCollider.transform.forward with { y = 0.0f };
        forward.Normalize();

        Vector3 right = GTPlayer.Instance.bodyCollider.transform.right with { y = 0.0f };
        right.Normalize();

        Vector3 b = (vector3.x * right + yQuest * Vector3.up + vector3.z * forward) * FlySpeed;
        attachedRigidbody.velocity = Vector3.Lerp(attachedRigidbody.velocity, b, acceleration);
    }

    public static void Platforms()
    {
        UpdatePlatform(ref leftplat, InputHandling.LeftGrip, GorillaTagger.Instance.leftHandTransform, true);
        UpdatePlatform(ref rightplat, InputHandling.RightGrip, GorillaTagger.Instance.rightHandTransform, false);
    }

    private static void UpdatePlatform(ref GameObject platform, float grip, Transform hand, bool left)
    {
        if (grip > 0.1f && platform == null)
            platform = SandboxNetworking.Spawn("Platform", hand.position, Vector3.up, hand.rotation, left, ThemeManager.Current);
        else if (grip < 0.1f && platform != null)
            DeletePlatform(ref platform);
    }

    private static void DeletePlatform(ref GameObject platform)
    {
        if (platform != null) SandboxNetworking.Delete(platform.GetComponent<NetworkedMonoObject>());
        platform = null;
    }

    public static void ClearPlatforms()
    {
        DeletePlatform(ref leftplat);
        DeletePlatform(ref rightplat);
    }

    public static GameObject CreatePlatform(Vector3 position, object[] args)
    {
        GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        platform.transform.SetParent(RefCache.SandboxContainer.transform, false);
        platform.transform.localScale = new Vector3(0.025f, 0.2f, 0.3f);
        platform.transform.SetPositionAndRotation(position, (Quaternion)args[0]);
        Material material = platform.GetComponent<Renderer>().material;
        material.shader = Shader.Find("GorillaTag/UberShader");
        material.color = (bool)args[1] ? ThemeManager.Accent((int)args[2]) : ThemeManager.ButtonOff;
        return platform;
    }

    public static void ComboMonke()
    {
        var rig = GorillaTagger.Instance.offlineVRRig;
        if (InputHandling.RightPrimary)
        {
            RightPrimaryEnable += Time.deltaTime;
            if (RightPrimaryEnable >= 0.5f)
            {
                rig.enabled = false;
                RightPrimaryEnable = 0f;
            }
        }
        else 
        {
            rig.enabled = true;
        }

        if (!rig.enabled && InputHandling.LeftPrimary)
        {
            LeftPrimaryEnable += Time.deltaTime;
            if (LeftPrimaryEnable >= 0.5f)
            {
                rig.headBodyOffset.x = 1800f;
                LeftPrimaryEnable = 0f;
            }
        }
        else 
        {
            rig.headBodyOffset.x = 0.0f;
        }
    }

    public static void Speedboost()
    {
        GorillaLocomotion.GTPlayer.Instance.maxJumpSpeed = speedboost;
    }

    public static void SummonTrippleT()
    {
        Plugin.tungtunggodsallowthiscreaturetobeenabled = true;
    }

    public static void UnaliveTrippleT()
    {
        Plugin.tungtunggodsallowthiscreaturetobeenabled = false;
    }
    
    private static bool OverlappingButton(VRRig vrrig, Vector3 position) =>
        new[] {
            vrrig.rightHandTransform.position,
            vrrig.leftHandTransform.position,
            vrrig.rightHand.syncPos,
            vrrig.leftHand.syncPos
        }.Any(handPos => Vector3.Distance(handPos, position) < threshold);

    public static void AntiReport(Action<VRRig, Vector3> onReport)
    {
        if (!NetworkSystem.Instance.InRoom) return;

        if (reportRig != null)
        {
            if (reportRig.isLocal)
                return;

            onReport?.Invoke(reportRig, reportRig.transform.position);
            reportRig = null;
            return;
        }

        foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
        {
            if (line.linePlayer != NetworkSystem.Instance.LocalPlayer) continue;
            Transform report = line.reportButton.gameObject.transform;

            foreach (var vrrig in from vrrig in VRRigCache.ActiveRigs where !vrrig.isLocal where OverlappingButton(vrrig, report.position) || (antiMute && OverlappingButton(vrrig, line.muteButton.gameObject.transform.position))select vrrig) onReport?.Invoke(vrrig, report.transform.position);
        }
    }

    public static float antiReportDelay;
    public static void AntiReportDisconnect()
    {
        AntiReport((vrrig, position) =>
        {
            NetworkSystem.Instance.ReturnToSinglePlayer();

            if (!(Time.time > antiReportDelay)) return;
            antiReportDelay = Time.time + 1f;
        });
    }
}