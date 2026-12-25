using System.IO;
using GorillaLocomotion;
using MonoSandbox;
using UnityEngine;
using UnityEngine.Rendering;

namespace TungTung
{
    internal static class TungFactory
    {
        private const float BaseHeight = 0.4f;

        private static readonly int[] PlayerLayers = { 8, 10, 11, 13, 14, 18, 24 };
        private static readonly string[] ShaderNames =
        {
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Lit",
            "GorillaTag/UberShader",
            "Unlit/Texture",
            "Standard"
        };

        public static int PlayerLayersMask
        {
            get { int m = 0; foreach (int l in PlayerLayers) m |= 1 << l; return m; }
        }

        public static int TungLayer = -1;
        public static int CollisionMask;

        private static Mesh mesh;
        private static Texture2D skin;
        private static Material material;
        private static PhysicsMaterial physMat;
        private static float baseScale;
        private static Vector3 boxCenter, boxSize;

        public static float Radius
        {
            get { EnsureAssets(); return Mathf.Max(boxSize.x, boxSize.y, boxSize.z) * 0.5f * baseScale; }
        }

        public static void ChooseLayer(GTPlayer player)
        {
            int loco = player != null ? player.locomotionEnabledLayers.value : 1;
            int[] candidates = { 23, 30, 9, 26, 27, 1 };
            int best = -1, bestScore = -1;
            foreach (int c in candidates)
            {
                if (((loco >> c) & 1) != 0) continue;
                int score = 0;
                for (int l = 0; l < 32; l++)
                    if (((loco >> l) & 1) != 0 && !Physics.GetIgnoreLayerCollision(c, l)) score++;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            if (best < 0) best = 23;
            TungLayer = best;

            int mask = 0;
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(best, l)) mask |= 1 << l;
            CollisionMask = mask & ~PlayerLayersMask;

            Plugin.Log.LogInfo($"Using layer {best} ({LayerMask.LayerToName(best)})");
        }

        public static GameObject CreateNetworked(Vector3 center, object[] args)
        {
            if (TungLayer < 0) ChooseLayer(GTPlayer.Instance);
            float size = Mathf.Clamp((float)args[1], TungSettings.SizeMin, TungSettings.SizeMax);
            TungObject tung = Create(center, (Quaternion)args[0], size);
            tung.transform.SetParent(RefCache.SandboxContainer.transform, true);
            tung.Body.linearVelocity = Vector3.ClampMagnitude((Vector3)args[2], 8f);
            return tung.gameObject;
        }

        private static TungObject Create(Vector3 centerWorld, Quaternion rotation, float size)
        {
            EnsureAssets();
            float scale = baseScale * size;

            var root = new GameObject("TungTung");
            root.layer = TungLayer >= 0 ? TungLayer : 0;
            root.transform.SetPositionAndRotation(centerWorld - rotation * (boxCenter * scale), rotation);
            root.transform.localScale = Vector3.one * scale;

            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            var col = root.AddComponent<BoxCollider>();
            col.center = boxCenter;
            col.size = boxSize;
            col.sharedMaterial = physMat;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = size * size * size;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.35f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.maxDepenetrationVelocity = 2.5f;
            rb.solverIterations = 10;
            rb.excludeLayers = PlayerLayersMask;

            var tung = root.AddComponent<TungObject>();
            tung.Init(rb, col);
            return tung;
        }

        public static void EnsureAssets()
        {
            if (mesh != null) return;

            mesh = ReadMesh(OpenAsset("tung.mesh"));
            Bounds b = mesh.bounds;
            baseScale = BaseHeight / Mathf.Max(0.0001f, b.size.y);
            boxCenter = b.center;
            boxSize = new Vector3(b.size.x * 0.68f, b.size.y, b.size.z * 0.64f);

            skin = LoadSkin();
            material = CreateMaterial("TungTung", skin);

            physMat = new PhysicsMaterial("TungTung")
            {
                dynamicFriction = 0.55f,
                staticFriction = 0.7f,
                bounciness = 0.1f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Average
            };
        }

        public static Material CreateMaterial(string name, Texture2D texture)
        {
            var result = new Material(PickShader()) { name = name };
            if (result.HasProperty("_BaseMap")) result.SetTexture("_BaseMap", texture);
            if (result.HasProperty("_MainTex")) result.SetTexture("_MainTex", texture);
            if (result.HasProperty("_BaseColor")) result.SetColor("_BaseColor", Color.white);
            if (result.HasProperty("_Color")) result.SetColor("_Color", Color.white);
            return result;
        }

        public static void DisposeAssets()
        {
            foreach (Object o in new Object[] { mesh, skin, material, physMat })
                if (o != null) Object.Destroy(o);
            mesh = null;
            skin = null;
            material = null;
            physMat = null;
        }

        private static Mesh ReadMesh(Stream stream)
        {
            using (var reader = new BinaryReader(stream))
            {
                if (new string(reader.ReadChars(4)) != "STMP")
                    throw new InvalidDataException("tung.mesh has a bad header");
                reader.ReadInt32();
                int count = reader.ReadInt32();
                Vector3[] vertices = ReadVectors(reader, count);
                Vector3[] normals = ReadVectors(reader, count);
                var uv = new Vector2[count];
                for (int i = 0; i < count; i++)
                    uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                var triangles = new int[reader.ReadInt32()];
                for (int i = 0; i < triangles.Length; i++)
                    triangles[i] = reader.ReadInt32();

                var m = new Mesh
                {
                    name = "TungTung",
                    indexFormat = IndexFormat.UInt32,
                    vertices = vertices,
                    normals = normals,
                    uv = uv,
                    triangles = triangles
                };
                m.RecalculateBounds();
                return m;
            }
        }

        private static Vector3[] ReadVectors(BinaryReader reader, int count)
        {
            var result = new Vector3[count];
            for (int i = 0; i < count; i++)
                result[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return result;
        }

        private static Texture2D LoadSkin()
        {
            using (Stream stream = OpenAsset("tung.png"))
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "TungTung" };
                tex.LoadImage(buffer.ToArray());
                tex.wrapMode = TextureWrapMode.Repeat;
                return tex;
            }
        }

        private static Shader PickShader()
        {
            foreach (string name in ShaderNames)
            {
                Shader s = Shader.Find(name);
                if (s != null) return s;
            }
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseMap")) return r.sharedMaterial.shader;
            return null;
        }

        private static Stream OpenAsset(string name) =>
            typeof(TungFactory).Assembly.GetManifestResourceStream("NetworkedMonoSandbox.Assets." + name)
            ?? throw new FileNotFoundException(name + " is missing from the plugin");
    }
}
