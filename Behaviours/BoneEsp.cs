using System.Collections.Generic;
using System.Linq;
using GorillaTag.CosmeticSystem;
using MonoSandbox.Networking;
using UnityEngine;
using static GorillaTag.CosmeticSystem.GTHardCodedBones.EBone;

namespace MonoSandbox.Behaviours
{
    [DefaultExecutionOrder(10000)]
    public class BoneEsp : MonoBehaviour
    {
        private const float BodyWidth = 0.018f, FingerWidth = 0.007f;

        private static readonly GTHardCodedBones.EBone[][] Body =
        {
            new[] { body, head, head_end },
            new[] { hand_L, forearm_L, upper_arm_L, head, upper_arm_R, forearm_R, hand_R },
        };

        private static readonly GTHardCodedBones.EBone[][] Fingers =
        {
            new[] { hand_L, thumb_01_L, thumb_02_L, thumb_03_L, thumb_03_L_end },
            new[] { hand_L, f_index_01_L, f_index_02_L, f_index_03_L, f_index_03_L_end },
            new[] { hand_L, f_middle_01_L, f_middle_02_L, f_middle_03_L, f_middle_03_L_end },
            new[] { hand_R, thumb_01_R, thumb_02_R, thumb_03_R, thumb_03_R_end },
            new[] { hand_R, f_index_01_R, f_index_02_R, f_index_03_R, f_index_03_R_end },
            new[] { hand_R, f_middle_01_R, f_middle_02_R, f_middle_03_R, f_middle_03_R_end },
        };

        public bool Enabled;

        private readonly Dictionary<VRRig, List<(Transform[] bones, LineRenderer line)>> skeletons =
            new Dictionary<VRRig, List<(Transform[], LineRenderer)>>();
        private Material material;

        private void LateUpdate()
        {
            HashSet<VRRig> friends = Enabled && Plugin.InRoom ? RemotePlayers.Rigs.ToHashSet() : new HashSet<VRRig>();
            foreach (VRRig gone in skeletons.Keys.Where(rig => !friends.Contains(rig)).ToArray())
            {
                foreach (var chain in skeletons[gone])
                    if (chain.line != null) Destroy(chain.line.gameObject);
                skeletons.Remove(gone);
            }

            foreach (VRRig rig in friends)
            {
                if (rig == null || rig.mainSkin == null) continue;
                if (!skeletons.TryGetValue(rig, out var chains)) skeletons[rig] = chains = Build(rig);

                Color color = Color.Lerp(rig.playerColor, Color.white, 0.5f + 0.4f * Mathf.Sin(Time.time * 4f));
                foreach (var (bones, line) in chains)
                {
                    for (int i = 0; i < bones.Length; i++) line.SetPosition(i, bones[i].position);
                    line.startColor = line.endColor = color;
                }
            }
        }

        private List<(Transform[], LineRenderer)> Build(VRRig rig)
        {
            if (material == null) material = new Material(Shader.Find("GUI/Text Shader"));

            GTHardCodedBones.TryGetBoneXforms(rig, out Transform[] all, out _);
            var result = new List<(Transform[], LineRenderer)>();
            foreach (var chain in Body.Concat(Fingers))
            {
                Transform[] bones = chain.Select(bone => all.ElementAtOrDefault((int)bone)).Where(bone => bone != null).ToArray();
                if (bones.Length < 2) continue;
                LineRenderer line = new GameObject("BoneEsp").AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.positionCount = bones.Length;
                line.numCapVertices = line.numCornerVertices = 4;
                line.widthMultiplier = Fingers.Contains(chain) ? FingerWidth : BodyWidth;
                result.Add((bones, line));
            }
            return result;
        }
    }
}
