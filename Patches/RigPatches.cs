#nullable enable
using HarmonyLib;

namespace MonoSandbox.Patches;

public class RigPatches
{
    [HarmonyPatch(typeof (VRRig), "OnDisable")]
    public static class RigDisablePatch
    {
        private static bool Prefix(VRRig __instance) => !__instance.isLocal;
    }

    [HarmonyPatch(typeof (VRRig), "PostTick")]
    public static class RigPostTickPatch
    {
        private static bool Prefix(VRRig __instance) => !__instance.isLocal || __instance.enabled;
    }
}