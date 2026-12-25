using System;
using MonoSandbox;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace TungTung
{
    internal class BoardButton : MonoBehaviour
    {
        private const float Debounce = 0.25f;
        private const float PressAnim = 0.14f;

        public Action OnPress;
        public TextMeshPro Label;
        public bool IsOn;

        private Transform visual;
        private MeshRenderer visualRenderer;
        private Material onMat, offMat;
        private Vector3 visualRestPos;
        private float depth;
        private float lastPress = -10f;

        public static BoardButton Create(Transform parent, string name, Vector2 size, Vector3 localPos,
            Material unpressed, Material pressed, TMP_FontAsset font, string text, Action onPress)
        {
            var go = new GameObject("TungTung_Btn_" + name);
            go.layer = 18;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            float d = Mathf.Min(size.x, size.y) * 0.35f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(size.x, size.y, d * 2.2f);
            box.center = new Vector3(0f, 0f, -d * 0.2f);

            var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vis.name = "Visual";
            Destroy(vis.GetComponent<Collider>());
            vis.layer = 0;
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = new Vector3(size.x, size.y, d);
            vis.transform.localPosition = new Vector3(0f, 0f, -d * 0.5f);

            var btn = go.AddComponent<BoardButton>();
            btn.visual = vis.transform;
            btn.visualRenderer = vis.GetComponent<MeshRenderer>();
            btn.visualRenderer.shadowCastingMode = ShadowCastingMode.Off;
            btn.offMat = unpressed;
            btn.onMat = pressed != null ? pressed : unpressed;
            btn.depth = d;
            btn.visualRestPos = vis.transform.localPosition;
            btn.OnPress = onPress;
            if (unpressed != null) btn.visualRenderer.sharedMaterial = unpressed;
            else btn.visualRenderer.material.color = new Color(0.75f, 0.75f, 0.72f);

            btn.Label = BoardMenu.MakeText(go.transform, "Label", font, text,
                new Vector3(0f, 0f, -d - 0.002f), new Vector2(size.x * 0.88f, size.y * 0.8f),
                TextAlignmentOptions.Center, new Color(0.196f, 0.196f, 0.196f));
            return btn;
        }

        public void SetOn(bool on)
        {
            IsOn = on;
            ApplyMaterial(on);
        }

        private void ApplyMaterial(bool lit)
        {
            Material m = lit ? onMat : offMat;
            if (m != null && visualRenderer != null) visualRenderer.sharedMaterial = m;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || Time.time < lastPress + Debounce) return;
            var indicator = other.GetComponent<GorillaTriggerColliderHandIndicator>();
            if (indicator == null) return;
            lastPress = Time.time;

            try { OnPress?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogError($"Button '{name}' failed: {e}"); }

            GorillaTagger t = GorillaTagger.Instance;
            if (t == null) return;
            try
            {
                if (t.offlineVRRig != null) t.offlineVRRig.PlayHandTapLocal(67, indicator.isLeftHand, 0.05f);
                t.StartVibration(indicator.isLeftHand, t.tapHapticStrength / 2f, t.tapHapticDuration);
            }
            catch (Exception) { }
        }

        private void Update()
        {
            float t = (Time.time - lastPress) / PressAnim;
            if (t >= 0f && t < 1f)
            {
                float sink = Mathf.Sin(t * Mathf.PI) * depth * 0.45f;
                visual.localPosition = visualRestPos + new Vector3(0f, 0f, sink);
                ApplyMaterial(true);
            }
            else if (visual.localPosition != visualRestPos)
            {
                visual.localPosition = visualRestPos;
                ApplyMaterial(IsOn);
            }
        }

        private void OnDisable()
        {
            if (visual != null) visual.localPosition = visualRestPos;
            ApplyMaterial(IsOn);
        }
    }
}
