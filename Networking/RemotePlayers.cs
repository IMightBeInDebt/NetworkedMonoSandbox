using System.Collections.Generic;
using System.Linq;
using MonoSandbox.Behaviours;
using MonoSandbox.Behaviours.Managers;
using MonoSandbox.Behaviours.UI;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace MonoSandbox.Networking
{
    public class RemotePlayers : MonoBehaviour
    {
        public struct State
        {
            private const int ColorSteps = 63;

            public int Item, Page, Theme, Selected, Color;
            public bool MenuOpen, Thrusting, Grabbing;

            public float ColorPosition
            {
                get => Color * 7f / ColorSteps;
                set => Color = Mathf.RoundToInt(value / 7f * ColorSteps);
            }

            public int Pack() =>
                (Item + 1) | (MenuOpen ? 1 << 4 : 0) | Page << 5 | Theme << 8 | (Selected + 1) << 10 | Color << 14
                | (Thrusting ? 1 << 20 : 0) | (Grabbing ? 1 << 21 : 0);

            public static State Unpack(int bits) => new State
            {
                Item = (bits & 15) - 1, MenuOpen = (bits >> 4 & 1) != 0, Page = bits >> 5 & 7, Theme = bits >> 8 & 3,
                Selected = (bits >> 10 & 15) - 1, Color = bits >> 14 & 63,
                Thrusting = (bits >> 20 & 1) != 0, Grabbing = (bits >> 21 & 1) != 0,
            };
        }

        private class Remote
        {
            public VRRig Rig;
            public State State;
            public int HeldItem = HeldItems.None;
            public GameObject Held;
            public SandboxMenu Menu;

            public void Remove()
            {
                if (Held != null) Destroy(Held);
                if (Menu != null) Destroy(Menu.gameObject);
            }
        }

        private const float PublishInterval = 0.1f;

        public GameObject MenuModel, MenuText;
        public SandboxMenu LocalMenu;
        public WeaponManager Weapons;
        public HammerManager Hammer;
        public GrenadeManager Grenades;
        public PhysGunManager PhysGun;

        private static readonly Dictionary<int, Remote> remotes = new Dictionary<int, Remote>();
        private static int published;
        private float nextPublish;

        public static bool IsThrusting(int actor) => remotes.TryGetValue(actor, out Remote remote) && remote.State.Thrusting;

        public static IEnumerable<VRRig> Rigs => remotes.Values.Select(remote => remote.Rig);

        public static GameObject HeldBy(int actor, int item) =>
            remotes.TryGetValue(actor, out Remote remote) && remote.HeldItem == item ? remote.Held : null;

        public static void Clear()
        {
            foreach (Remote remote in remotes.Values) remote.Remove();
            remotes.Clear();
            published = 0;
        }

        private void LateUpdate()
        {
            if (!Plugin.InRoom || !PhotonNetwork.InRoom) return;
            Publish();

            var seen = new HashSet<int>();
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal || rig.Creator == null) continue;
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(rig.Creator.ActorNumber);
                if (!SandboxNet.PlayerHasSandbox(player) || !seen.Add(player.ActorNumber)) continue;
                Show(player, rig);
            }

            foreach (int gone in remotes.Keys.Where(actor => !seen.Contains(actor)).ToArray())
            {
                remotes[gone].Remove();
                remotes.Remove(gone);
            }
        }

        private void Publish()
        {
            if (Time.time < nextPublish) return;
            int state = LocalState().Pack();
            if (state == published) return;
            published = state;
            nextPublish = Time.time + PublishInterval;
            SandboxNet.PublishState(state);
        }

        private State LocalState()
        {
            var state = new State
            {
                Item = Weapons.HeldWeapon != null ? Weapons.currentWeapon
                    : Hammer.editMode ? HeldItems.Hammer
                    : Grenades.Holding ? HeldItems.Grenade
                    : PhysGun.editMode ? HeldItems.PhysGun
                    : HeldItems.None,
                MenuOpen = LocalMenu.gameObject.activeSelf,
                Page = LocalMenu._currentPage,
                Theme = ThemeManager.Current,
                Selected = LocalMenu.Selected,
                Grabbing = PhysGun.Grabbing,
                Thrusting = InputHandling.RightGrip > 0.3f
                    && SandboxObjects.All.Any(t => t.SpawnKey == "Thruster" && t.Creator == SandboxNet.LocalActor),
            };
            if (state.Item == HeldItems.ToolGun) state.ColorPosition = Weapons.ColorPosition;
            return state;
        }

        private void Show(Player player, VRRig rig)
        {
            remotes.TryGetValue(player.ActorNumber, out Remote remote);
            if (remote == null || remote.Rig != rig)
            {
                remote?.Remove();
                remotes[player.ActorNumber] = remote = new Remote { Rig = rig };
            }

            State state = remote.State = State.Unpack(SandboxNet.StateOf(player));
            Transform rightPalm = rig.rightHandTransform.parent.Find("palm.01.R");
            Transform leftPalm = rig.leftHandTransform.parent.Find("palm.01.L");
            if (rightPalm == null || leftPalm == null) return;

            if (remote.HeldItem != state.Item)
            {
                if (remote.Held != null) Destroy(remote.Held);
                remote.Held = null;
                remote.HeldItem = state.Item;
                if (state.Item >= 0 && state.Item < HeldItems.Models.Length)
                {
                    remote.Held = HeldItems.Create(state.Item, rightPalm);
                    foreach (Collider collider in remote.Held.GetComponentsInChildren<Collider>()) collider.enabled = false;
                }
            }
            if (remote.Held != null)
            {
                if (state.Item == HeldItems.ToolGun) HeldItems.SetToolColor(remote.Held, state.ColorPosition);
                else if (state.Item == HeldItems.PhysGun)
                {
                    HeldItems.SetPhysGunActive(remote.Held, state.Grabbing);
                    PhysGunBeam beam = remote.Held.GetComponent<PhysGunBeam>();
                    NetworkedMonoObject grabbed = state.Grabbing
                        ? SandboxObjects.All.FirstOrDefault(t => t.Held && t.Owner == player.ActorNumber && t.Parts != null && t.Parts.Length > 0)
                        : null;
                    if (grabbed == null) beam.PointAt(rightPalm, PhysGunBeam.Aim(rightPalm, out RaycastHit hit), hit);
                    else
                    {
                        beam.Grabbing = true;
                        beam.End = grabbed.Parts[0].Transform.position;
                    }
                }
            }

            if (remote.Menu == null)
            {
                if (!state.MenuOpen) return;
                GameObject menu = Instantiate(MenuModel);
                menu.name = "RemoteList";
                remote.Menu = menu.AddComponent<SandboxMenu>();
                remote.Menu.IsRemote = true;
                remote.Menu.Hand = leftPalm;
                remote.Menu._text = MenuText;
            }
            if (remote.Menu.gameObject.activeSelf != state.MenuOpen) remote.Menu.gameObject.SetActive(state.MenuOpen);
            remote.Menu.ShowRemote(state.Page, state.Selected, state.Theme);
        }
    }
}
