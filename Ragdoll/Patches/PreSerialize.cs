using System;
using GorillaLocomotion;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using Plugin = Ragdoll.Main;

#nullable disable
namespace Patches;

[HarmonyPatch(typeof (PhotonNetwork), "RunViewUpdate")]
public class PreSerialize
{
  public static void Prefix()
  {
    if (!Plugin.isDead || !((Object) Plugin.Ragdoll != (Object) null))
      return;
    Console.WriteLine($"[Ragdoll] PRE tagger={GorillaTagger.Instance.transform.position} GTPlayer={GTPlayer.Instance.transform.position} VRRig={VRRig.LocalRig.transform.position}");
    Plugin.SyncRigToRagdoll(VRRig.LocalRig);
  }

  public static void Postfix()
  {
    if (!Plugin.isDead || !((Object) Plugin.Ragdoll != (Object) null))
      return;
    Plugin.instance.UpdateRigPos();
    Console.WriteLine($"[Ragdoll] POST tagger={GorillaTagger.Instance.transform.position} GTPlayer={GTPlayer.Instance.transform.position}");
  }
}
