using BepInEx;
using GorillaLocomotion;
using HarmonyLib;
using MonoSandbox.Behaviours.UI;
using MonoSandbox.Networking;
using System;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using Menu.Mods;
using MonoSandbox.Behaviours;
using MonoSandbox.Behaviours.Managers;
using UnityEngine;
using UnityEngine.UI;
using GorillaLibrary;
using GorillaLibrary.Attributes;
using TungTung;

namespace MonoSandbox
{
    [ModdedGamemode]
    [BepInDependency("dev.gorillalibrary")]
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin Instance;

        private Harmony _harmony = new Harmony(PluginInfo.GUID);
        
        public static bool OverrideUtilla = false;
        private float joystickTimerEnable = 0f;
        private float joystickTimerDisable = 0f;

        public static bool nextbotCooldown1 = true;
        public static bool nextbotCooldown2 = true;
        public static bool nextbotCooldown3 = true;
        public static bool nextbotCooldown4 = true;
        
        public static bool tungtunggodsallowthiscreaturetobeenabled = false;
        
        public static bool InRoom;
        private bool _initialized;

        private AssetBundle _bundle;
        private AssetBundle _bundleExtras;

        public GameObject _list, _itemsContainer;
        public AudioClip _pageOpen, _itemOpen;

        public static SandboxMenu _listManager;
        
        private BoxManager boxManager;
        private GravityManager gravityManager;
        private SphereManager sphereManager;
        private BeanManager beanManager;
        private CrateManager crateManager;
        private BathManager bathManager;
        private CouchManager couchManager;
        private RagdollManager ragdollManager;
        private AirStrikeManager airstrikeManager;
        private SpringManager springManager;
        private WeldManager weldManager;
        private FreezeManager freezeManager;
        private PhysGunManager physGunManager;
        private ThrusterManager thrusterManager;
        private C4Manager C4Control;
        private BalloonManager balloonManager;
        public WeaponManager weaponManager;
        private HammerManager hammerManager;
        private GrenadeManager grenadeManager;
        private BoneEsp boneEsp;
        
        internal static ManualLogSource Log;
        internal static TungSettings Settings;

        private GameObject runtimeRoot;
        
        private void Awake()
        {
            Log = Logger;
            Settings = new TungSettings(Config);
        }
        
        public void OnEnable()
        {
            ResetTools();
        }

        private void ResetTools()
        {
            if (!_initialized) return;

            ragdollManager.IsEditing = false;
            springManager.editMode = false;
            weaponManager.editMode = false;
            thrusterManager.editMode = false;
            C4Control.editMode = false;
            boxManager.IsEditing = false;
            sphereManager.IsEditing = false;
            beanManager.IsEditing = false;
            crateManager.IsEditing = false;
            weldManager.editMode = false;
            bathManager.IsEditing = false;
            balloonManager.editMode = false;
            freezeManager.editMode = false;
            physGunManager.editMode = false;
            gravityManager.editMode = false;
            airstrikeManager.editMode = false;
            couchManager.IsEditing = false;
            hammerManager.editMode = false;
            grenadeManager.editMode = false;
        }

        private void OnDestroy()
        {
            Teardown();
            TungFactory.DisposeAssets();
        }

        private void Teardown()
        {
            if (runtimeRoot == null) return;
            Destroy(runtimeRoot);
            runtimeRoot = null;
        }
        
        public void OnDisable()
        {
            Teardown();
            
            ResetTools();
            _harmony.UnpatchSelf();
            _list?.SetActive(enabled);
        }

        public Plugin()
        {
            Instance = this;
            _harmony = new Harmony(PluginInfo.GUID);
            Events.Core.OnGameInitialized += () => OnGameInitialized(this, EventArgs.Empty);
            _harmony.PatchAll();
        }
        
        public void OnGameInitialized(object sender, EventArgs e)
        {
            foreach (var name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                Debug.Log("[MonoSandbox] EMBEDDED: " + name);
            
            VRRig rig = GorillaTagger.Instance.offlineVRRig;
            RefCache.LHand = rig.leftHandTransform.parent.Find("palm.01.L").gameObject;
            RefCache.RHand = rig.rightHandTransform.parent.Find("palm.01.R").gameObject;

            gameObject.AddComponent<InputHandling>();

            RefCache.AimMask = GTPlayer.Instance.locomotionEnabledLayers | 1 << 8;

            _itemsContainer = new GameObject("ItemFolderMono");
            RefCache.SandboxContainer = _itemsContainer;
            _itemsContainer.AddComponent<SandboxNetworking>();
            SandboxObjects.RegisterFactory("Tung", (point, normal, args) => TungFactory.CreateNetworked(point, args));
            SandboxObjects.RegisterFactory("Platform", (point, normal, args) => ModsManager.CreatePlatform(point, args));
    
            var asm = Assembly.GetExecutingAssembly();
            var stream = asm.GetManifestResourceStream("NetworkedMonoSandbox.Assets.sandboxbundle");

            if (stream == null)
            {
                Console.WriteLine("[MonoSandbox] sandboxbundle stream is NULL despite name matching manifest list!");
            }
            else
            {
                Console.WriteLine($"[MonoSandbox] sandboxbundle stream OK, length={stream.Length}");
            }

            _bundle = AssetBundle.LoadFromStream(stream);
            
            var asmExtras = Assembly.GetExecutingAssembly();
            var streamExtras = asmExtras.GetManifestResourceStream("NetworkedMonoSandbox.Assets.extrasbundle");

            if (streamExtras == null)
            {
                Console.WriteLine("[MonoSandbox] extrasbundle stream is NULL despite name matching manifest list!");
            }
            else
            {
                Console.WriteLine($"[MonoSandbox] extrasbundle stream OK, length={streamExtras.Length}");
            }

            _bundleExtras = AssetBundle.LoadFromStream(streamExtras);

            #region Create Managers

            physGunManager = _itemsContainer.AddComponent<PhysGunManager>();

            HeldItems.Models[HeldItems.PhysGun] = _bundleExtras.LoadAsset<GameObject>("gravitygun");
            HeldItems.PhysGunIdle = _bundleExtras.LoadAsset<Texture2D>("gravguno");
            HeldItems.PhysGunActive = _bundleExtras.LoadAsset<Texture2D>("gravgunb");
            
            RefCache.Default = _bundle.LoadAsset<Material>("Default");
            RefCache.Selection = _bundle.LoadAsset<Material>("Selection");
            RefCache.PageSelection = _bundle.LoadAsset<AudioClip>("Step1");
            RefCache.ItemSelection = _bundle.LoadAsset<AudioClip>("Step2");

            C4Control = _itemsContainer.AddComponent<C4Manager>();
            C4Control.C4Model = _bundle.LoadAsset<GameObject>("C4_Weapon");
            C4Control.Mine = _bundle.LoadAsset<GameObject>("Mine_02");
            C4Control.ExplodeModel = _bundle.LoadAsset<GameObject>("Explosion");

            boxManager = _itemsContainer.AddComponent<BoxManager>();

            sphereManager = _itemsContainer.AddComponent<SphereManager>();
            sphereManager.Softbody = _bundle.LoadAsset<GameObject>("BoneSphere");

            sphereManager.Entity = _bundle.LoadAsset<GameObject>("Demon");
            beanManager = _itemsContainer.AddComponent<BeanManager>();
            beanManager.Explosion = _bundle.LoadAsset<GameObject>("Explosion");
            beanManager.Barrel = _bundle.LoadAsset<GameObject>("Barrel");

            gravityManager = _itemsContainer.AddComponent<GravityManager>();

            couchManager = _itemsContainer.AddComponent<CouchManager>();
            couchManager.Couch = _bundle.LoadAsset<GameObject>("Couch");

            crateManager = _itemsContainer.AddComponent<CrateManager>();
            crateManager.Crate = _bundle.LoadAsset<GameObject>("Crate");

            bathManager = _itemsContainer.AddComponent<BathManager>();
            bathManager.Bath = _bundle.LoadAsset<GameObject>("Bath");

            springManager = _itemsContainer.AddComponent<SpringManager>();

            ragdollManager = _itemsContainer.AddComponent<RagdollManager>();

            airstrikeManager = _itemsContainer.AddComponent<AirStrikeManager>();
            airstrikeManager.ExplodeModel = _bundle.LoadAsset<GameObject>("Explosion");
            airstrikeManager.CursorModel = _bundle.LoadAsset<GameObject>("Cursor");
            airstrikeManager.AirStrikeModel = _bundle.LoadAsset<GameObject>("Missile");

            thrusterManager = _itemsContainer.AddComponent<ThrusterManager>();
            thrusterManager.ThrusterModel = _bundle.LoadAsset<GameObject>("Thruster 1");
            thrusterManager.ThrustParticles = _bundle.LoadAsset<GameObject>("Thruster 2");

            weaponManager = _itemsContainer.AddComponent<WeaponManager>();
            string[] weapons = { "Pistol", "Shotgun", "Cannon", "SniperRifle", "LaserGun", "Banan", "ToolGun", "AssaultRifle", "Hammer_Weapon", "Grenade" };
            for (int i = 0; i < weapons.Length; i++) HeldItems.Models[i] = _bundle.LoadAsset<GameObject>(weapons[i]);
            weaponManager.MelonModel = _bundle.LoadAsset<GameObject>("Melon");
            weaponManager.MelonExplodeModel = _bundle.LoadAsset<GameObject>("MelonExplode");
            weaponManager.HitPointParticle = _bundle.LoadAsset<GameObject>("HitPoint");
            weaponManager.LaserExplode = _bundle.LoadAsset<GameObject>("Explosion 2");

            weldManager = _itemsContainer.AddComponent<WeldManager>();

            freezeManager = _itemsContainer.AddComponent<FreezeManager>();

            balloonManager = _itemsContainer.AddComponent<BalloonManager>();
            balloonManager.Balloon = _bundle.LoadAsset<GameObject>("Balloon");

            ragdollManager.Body = _bundle.LoadAsset<GameObject>("Body");
            ragdollManager.Gorilla = _bundle.LoadAsset<GameObject>("GorillaBody");

            hammerManager = _itemsContainer.AddComponent<HammerManager>();

            grenadeManager = _itemsContainer.AddComponent<GrenadeManager>();
            grenadeManager.Explode = _bundle.LoadAsset<GameObject>("Explosion");

            _initialized = true;

            #endregion
            
            #region Spawn Da List

            GameObject menuModel = _bundle.LoadAsset<GameObject>("List");
            _list = Instantiate(menuModel);
            _listManager = _list.AddComponent<SandboxMenu>();
            _listManager._text = _bundle.LoadAsset<GameObject>("Temp");
            _listManager.Hand = RefCache.LHand.transform;

            _list.name = "List";
            _list.SetActive(false);
            _list.transform.GetChild(0).GetChild(0).GetChild(1).GetComponent<Text>().text = PluginInfo.Version;

            RemotePlayers remotePlayers = _itemsContainer.AddComponent<RemotePlayers>();
            remotePlayers.MenuModel = menuModel;
            remotePlayers.MenuText = _listManager._text;
            remotePlayers.LocalMenu = _listManager;
            remotePlayers.Weapons = weaponManager;
            remotePlayers.Hammer = hammerManager;
            remotePlayers.Grenades = grenadeManager;
            remotePlayers.PhysGun = physGunManager;

            boneEsp = _itemsContainer.AddComponent<BoneEsp>();
            _itemsContainer.AddComponent<NetLog>();

            #endregion

            ResetTools();
        }

        [ModdedGamemodeJoin]
        public void OnJoin(string gamemode)
        {
            InRoom = true;

            RemotePlayers.Clear();
            SandboxNet.AnnouncePresence(true);
            SandboxNetworking.RequestFullSync();
        }

        [ModdedGamemodeLeave]
        public void OnLeave(string gamemode)
        {
            InRoom = false;

            SandboxNetworking.Clear();
            RemotePlayers.Clear();
            SandboxNet.AnnouncePresence(false);

            _listManager.modsButtons[0] = false; // all mods disabled
            _listManager.modsButtons[1] = false;
            _listManager.modsButtons[2] = false;
            _listManager.modsButtons[3] = false;
            _listManager.modsButtons[SandboxMenu.BoneEspButton] = false;
            tungtunggodsallowthiscreaturetobeenabled = false;

            GorillaLocomotion.GTPlayer.Instance.maxJumpSpeed = 6.5f;

            _list.SetActive(false);
        }

        public void Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
        }

        public void Update()
        {
            if (!tungtunggodsallowthiscreaturetobeenabled)
            {
                Teardown();
            }
            else if (runtimeRoot == null)
            {
                runtimeRoot = new GameObject("TungTung_Runtime");
                DontDestroyOnLoad(runtimeRoot);
                var manager = runtimeRoot.AddComponent<TungManager>();
                manager.Init(Settings);
                runtimeRoot.AddComponent<BoardMenu>().Init(Settings, manager);
            }

            if (!OverrideUtilla && InputHandling.leftJoystickDown)
            {
                joystickTimerEnable += Time.deltaTime;

                if (joystickTimerEnable >= 1f)
                {
                    OverrideUtilla = true;
                    Notifications.NotifiLib.SendNotification("<color=red>[Utilla Override]</color><color=grey>Toggled Ragdoll <color=green>On</color></color>");
                    ModsManager.AntiReportDisconnect();
                    joystickTimerEnable = 0f;
                }
            }
            else 
            {
                joystickTimerEnable = 0f;
            }

            if (OverrideUtilla && InputHandling.rightJoystickDown)
            {
                joystickTimerDisable += Time.deltaTime;

                if (joystickTimerDisable >= 1f)
                {
                    OverrideUtilla = false;
                    Notifications.NotifiLib.SendNotification("<color=red>[Utilla Override]</color><color=grey>Toggled Ragdoll <color=red>Off</color></color>");
                    ModsManager.AntiReportDisconnect();
                    joystickTimerDisable = 0f;
                }
            }
            else
            {
                joystickTimerDisable = 0f;
            }
            
            if (!_initialized || _listManager == null)
                return;
            
            boneEsp.Enabled = _listManager.modsButtons[SandboxMenu.BoneEspButton];

            if (_listManager.modsButtons[0]) // fly
            {
                ModsManager.Fly();
            }
            
            if (_listManager.modsButtons[1]) // iron monke
            {
                ModsManager.IronMonke();
            }

            if (_listManager.modsButtons[2]) // platforms
            {
                ModsManager.Platforms();
            }
            else
            {
                ModsManager.ClearPlatforms();
            }

            if (_listManager.modsButtons[3]) // speedboost
            {
                ModsManager.Speedboost();
            }
            else // speedbost disabled
            {
                GorillaLocomotion.GTPlayer.Instance.maxJumpSpeed = 6.5f;
            }

            if (GTPlayer.Instance != null) RefCache.HitExists = Physics.Raycast(GTPlayer.Instance.RightHand.controllerTransform.position, GTPlayer.Instance.RightHand.controllerTransform.forward, out RefCache.Hit, 2000, RefCache.AimMask);

            #region List

            if (enabled && _initialized && InRoom)
            {
                bool isActive = InputHandling.LeftPrimary;

                if (_list.activeInHierarchy)
                {
                    boxManager.IsEditing = _listManager.objectButtons[0] || _listManager.objectButtons[7];
                    boxManager.IsPlane = _listManager.objectButtons[7];
                    sphereManager.IsEditing = _listManager.objectButtons[1] || _listManager.objectButtons[11] ||  _listManager.objectButtons[8];
                    sphereManager.IsEnemy =  _listManager.objectButtons[8];
                    sphereManager.IsSoftbody = _listManager.objectButtons[11];
                    beanManager.IsEditing = _listManager.objectButtons[2] || _listManager.objectButtons[4] || _listManager.objectButtons[5];
                    beanManager.IsBarrel = _listManager.objectButtons[4];
                    beanManager.IsWheel = _listManager.objectButtons[5];
                    ragdollManager.IsEditing = _listManager.objectButtons[9];
                    ragdollManager.UseGorilla = _listManager.objectButtons[9];
                    crateManager.IsEditing = _listManager.objectButtons[3];
                    couchManager.IsEditing = _listManager.objectButtons[6];
                    bathManager.IsEditing = _listManager.objectButtons[10];

                    weaponManager.editMode = _listManager.weaponButtons[0] || _listManager.weaponButtons[1] || _listManager.weaponButtons[2] || _listManager.weaponButtons[4] || _listManager.weaponButtons[3] || _listManager.weaponButtons[7] || _listManager.weaponButtons[8] || _listManager.toolButtons[4];
                    C4Control.editMode = _listManager.weaponButtons[5] || _listManager.weaponButtons[9];
                    C4Control.IsMine = _listManager.weaponButtons[9];
                    airstrikeManager.editMode = _listManager.weaponButtons[6];
                    hammerManager.editMode = _listManager.weaponButtons[11];
                    grenadeManager.editMode = _listManager.weaponButtons[10];

                    if (_listManager.weaponButtons[0]) weaponManager.currentWeapon = 0;
                    else if (_listManager.weaponButtons[1]) weaponManager.currentWeapon = 1;
                    else if (_listManager.weaponButtons[4]) weaponManager.currentWeapon = 2;
                    else if (_listManager.weaponButtons[3]) weaponManager.currentWeapon = 3;
                    else if (_listManager.weaponButtons[7]) weaponManager.currentWeapon = 4;
                    else if (_listManager.weaponButtons[8]) weaponManager.currentWeapon = 5;
                    else if (_listManager.toolButtons[4]) weaponManager.currentWeapon = 6;
                    else if (_listManager.weaponButtons[2]) weaponManager.currentWeapon = 7;

                    weldManager.editMode = _listManager.toolButtons[0];
                    thrusterManager.editMode = _listManager.toolButtons[1];
                    springManager.editMode = _listManager.toolButtons[2];
                    physGunManager.editMode = _listManager.toolButtons[3];
                    freezeManager.editMode = _listManager.toolButtons[5];
                    gravityManager.editMode = _listManager.toolButtons[6];
                    balloonManager.editMode = _listManager.toolButtons[7];

                    int util = Array.IndexOf(_listManager.utilButtons, true);
                    if (util >= 0)
                    {
                        _listManager.utilButtons[util] = false;
                        RunUtil(util);
                    }

                    int theme = Array.IndexOf(_listManager.settingsButtons, true);
                    if (theme >= 0 && theme < 4) ThemeManager.Current = theme;

                    if (_listManager.settingsButtons[4]) // speedboost strength
                    {
                        _listManager.settingsButtons[4] = false;
                    }

                    if (_listManager.settingsButtons[5]) // small boost
                    {
                        SettingsManager.SmallSpeedboost();
                        _listManager.settingsButtons[5] = true;
                        _listManager.settingsButtons[6] = false;
                        _listManager.settingsButtons[7] = false;
                    }

                    if (_listManager.settingsButtons[6]) // medium boost
                    {
                        SettingsManager.MediumSpeedboost();
                        _listManager.settingsButtons[6] = true;
                        _listManager.settingsButtons[7] = false;
                        _listManager.settingsButtons[5] = false;
                    }

                    if (_listManager.settingsButtons[7]) // large boost
                    {
                        SettingsManager.LargeSpeedboost();
                        _listManager.settingsButtons[6] = false;
                        _listManager.settingsButtons[7] = true;
                        _listManager.settingsButtons[5] = false;
                    }
                    
                    if (_listManager.settingsButtons[8]) // fly speeds
                    {
                        _listManager.settingsButtons[8] = false;
                    }

                    if (_listManager.settingsButtons[9]) // slow fly
                    {
                        SettingsManager.SlowFly();
                        _listManager.settingsButtons[11] = false;
                        _listManager.settingsButtons[10] = false;
                        _listManager.settingsButtons[9] = true;
                    }

                    if (_listManager.settingsButtons[10]) // medium fly
                    {
                        SettingsManager.MediumFly();
                        _listManager.settingsButtons[11] = false;
                        _listManager.settingsButtons[10] = true;
                        _listManager.settingsButtons[9] = false;
                    }

                    if (_listManager.settingsButtons[11]) // fast fly
                    {
                        SettingsManager.FastFly();
                        _listManager.settingsButtons[11] = true;
                        _listManager.settingsButtons[10] = false;
                        _listManager.settingsButtons[9] = false;
                    }
                }

                if (_list.activeSelf == isActive) return;
                _list.SetActive(isActive);
            }
            else
            {
                if (_list != null && _list.activeSelf)
                {
                    _list.SetActive(false);
                }
                ResetTools();
            }
            #endregion
        }

        private static void RunUtil(int util)
        {
            switch (util)
            {
                case 0: SandboxNetworking.Delete(SandboxObjects.All.ToArray()); break;
                case 1: SandboxNetworking.DeleteOwn("Thruster"); break;
                case 2: SandboxNetworking.DeleteOwn("Spring"); break;
                case 3: SandboxNetworking.DeleteOwn("Balloon"); break;
                case 4: case 5: case 6: case 7:
                    UtilsManager.SetWeather(util - 4);
                    SandboxNet.Raise(SandboxEventCode.Weather, util - 4);
                    break;
                case 8: ModsManager.SummonTrippleT(); break;
                case 9: ModsManager.UnaliveTrippleT(); break;
            }
        }
    }
}
