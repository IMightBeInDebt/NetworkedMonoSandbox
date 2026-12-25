using System;
using System.Collections.Generic;
using MonoSandbox;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace TungTung
{
    internal class BoardMenu : MonoBehaviour
    {
        private const string HeaderName = "CodeOfConductHeadingText";
        private const string BodyName = "COCBodyText";
        private const float FadeTime = 0.18f;

        private TungSettings settings;
        private TungManager manager;

        private TextMeshPro baseHeader, baseBody;
        private Transform root;
        private Transform settingsPage;
        private BoardButton openButton;
        private BoardButton enabledBtn, rapidBtn;
        private TextMeshPro rateValue, sizeValue, statusText, countText;
        private TextMeshPro openCaption;
        private readonly List<TextMeshPro> pageTexts = new List<TextMeshPro>();
        private readonly List<float> pageTextAlpha = new List<float>();

        private bool onSettings;
        private float transitionStart = -10f;
        private float nextSearch;
        private float nextRefresh;
        private int searchAttempts;

        private readonly List<KeyValuePair<Renderer, bool>> hiddenRenderers = new List<KeyValuePair<Renderer, bool>>();
        private readonly List<KeyValuePair<Collider, bool>> disabledColliders = new List<KeyValuePair<Collider, bool>>();

        public void Init(TungSettings s, TungManager m)
        {
            settings = s;
            manager = m;
        }

        private void Update()
        {
            if (root == null)
            {
                if (Time.time >= nextSearch)
                {
                    nextSearch = Time.time + 2f;
                    TryBuild();
                }
                return;
            }
            if (baseBody == null || baseHeader == null)
            {
                Teardown();
                return;
            }

            AnimateTransition();
            if (onSettings && Time.time >= nextRefresh)
            {
                nextRefresh = Time.time + 0.2f;
                RefreshValues();
            }
        }

        private void LateUpdate()
        {
            if (!onSettings) return;
            foreach (var kv in hiddenRenderers)
                if (kv.Key != null) kv.Key.forceRenderingOff = true;
        }

        private void OnDestroy() => Teardown();

        private static bool HasAncestor(Transform t, string nameContains)
        {
            for (Transform p = t.parent; p != null; p = p.parent)
                if (p.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private TextMeshPro FindSceneText(string prefix, Vector3? near)
        {
            TextMeshPro best = null;
            float bestScore = float.MaxValue;
            foreach (TextMeshPro t in Resources.FindObjectsOfTypeAll<TextMeshPro>())
            {
                if (t == null || !t.name.StartsWith(prefix) || t.name.Contains("(Clone)")) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                if (root != null && t.transform.IsChildOf(root)) continue;
                float score = HasAncestor(t.transform, "TreeRoom") ? 0f : 1000f;
                if (near.HasValue) score += Vector3.Distance(t.transform.position, near.Value);
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        private void TryBuild()
        {
            searchAttempts++;
            baseHeader = FindSceneText(HeaderName, null);
            baseBody = baseHeader != null ? FindSceneText(BodyName, baseHeader.transform.position) : null;
            if (baseHeader == null || baseBody == null)
            {
                if (searchAttempts == 5) Plugin.Log.LogWarning("Code of Conduct board not found yet, still looking");
                return;
            }

            try
            {
                Build();
                Plugin.Log.LogInfo("Attached to Code of Conduct board");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Failed to build board menu: " + e);
                Teardown();
                nextSearch = Time.time + 30f;
            }
        }

        private void Build()
        {
            var corners = new Vector3[4];
            baseBody.rectTransform.GetWorldCorners(corners);
            Vector3 right = corners[3] - corners[0];
            Vector3 up = corners[1] - corners[0];
            float W = right.magnitude, H = up.magnitude;
            right /= W;
            up /= H;
            Vector3 towardViewer = -Vector3.Cross(right, up).normalized;
            Vector3 center = (corners[0] + corners[2]) * 0.5f;

            root = new GameObject("TungTung_BoardMenu").transform;
            root.SetParent(baseBody.transform.parent, true);
            root.SetPositionAndRotation(center + towardViewer * 0.004f, Quaternion.LookRotation(-towardViewer, up));
            root.localScale = Vector3.one;
            Vector3 ls = root.lossyScale;
            root.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);

            var hc = new Vector3[4];
            baseHeader.rectTransform.GetWorldCorners(hc);
            Vector3 hCenter = root.InverseTransformPoint((hc[0] + hc[2]) * 0.5f);
            float hWidth = Vector3.Distance(hc[0], hc[3]);
            float hHeight = Vector3.Distance(hc[0], hc[1]);

            ModeSelectButton template = Object.FindFirstObjectByType<ModeSelectButton>(FindObjectsInactive.Include);
            Material unpressed = template != null ? template.unpressedMaterial : null;
            Material pressed = template != null ? template.pressedMaterial : null;
            TMP_FontAsset font = baseBody.font;
            Color textColor = baseBody.color;

            float unit = Mathf.Clamp(Mathf.Min(H / 9f, W / 7f), 0.045f, 0.085f);

            Vector3 cornerPos = new Vector3(W * 0.5f - unit * 0.75f, -H * 0.5f + unit * 0.7f, 0f);
            foreach (Transform tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!tr.name.StartsWith("UtillaButton_")) continue;
                Vector3 lp = root.InverseTransformPoint(tr.position);
                if (Mathf.Abs(lp.x - cornerPos.x) < unit * 1.6f && Mathf.Abs(lp.y - cornerPos.y) < unit * 1.6f)
                    cornerPos = new Vector3(cornerPos.x, lp.y + unit * 1.35f, 0f);
            }
            openButton = BoardButton.Create(root, "Open", new Vector2(unit * 1.1f, unit * 0.9f), cornerPos,
                unpressed, pressed, font, "<b>></b>", () => SetPage(true));
            openCaption = MakeText(root, "OpenCaption", font, "TUNG TUNG",
                cornerPos + new Vector3(-unit * 1.75f, 0f, -0.002f), new Vector2(unit * 2.3f, unit * 0.45f),
                TextAlignmentOptions.Right, textColor);

            settingsPage = new GameObject("SettingsPage").transform;
            settingsPage.SetParent(root, false);

            Track(MakeText(settingsPage, "Title", font, "TUNG TUNG SAHUR", new Vector3(hCenter.x, hCenter.y, -0.002f),
                new Vector2(Mathf.Max(hWidth, W * 0.5f), Mathf.Max(hHeight, unit)), TextAlignmentOptions.Center, textColor));

            const int rows = 6;
            float top = Mathf.Min(H * 0.5f - unit * 0.6f, hCenter.y - hHeight * 0.5f - unit * 0.2f);
            float bottom = -H * 0.5f + unit * 1.6f;
            float rowH = (top - bottom) / rows;
            float bh = Mathf.Min(unit, rowH * 0.82f);
            float labelX = -W * 0.5f + W * 0.06f;
            float labelW = W * 0.44f;
            float ctrlX = W * 0.22f;

            float RowY(int i) => top - rowH * (i + 0.5f);

            TextMeshPro Label(string id, string text, float y) =>
                MakeText(settingsPage, "Label_" + id, font, text, new Vector3(labelX + labelW * 0.5f, y, -0.002f),
                    new Vector2(labelW, bh * 0.7f), TextAlignmentOptions.Left, textColor);

            Track(Label("Enabled", "ENABLED", RowY(0)));
            enabledBtn = BoardButton.Create(settingsPage, "Enabled", new Vector2(bh * 2.4f, bh),
                new Vector3(ctrlX, RowY(0), 0f), unpressed, pressed, font, "ON",
                () => settings.Enabled.Value = !settings.Enabled.Value);
            Track(enabledBtn.Label);

            Track(Label("Rapid", "RAPID FIRE", RowY(1)));
            rapidBtn = BoardButton.Create(settingsPage, "Rapid", new Vector2(bh * 2.4f, bh),
                new Vector3(ctrlX, RowY(1), 0f), unpressed, pressed, font, "OFF",
                () => settings.RapidFire.Value = !settings.RapidFire.Value);
            Track(rapidBtn.Label);

            Track(Label("Rate", "SPAWN RATE", RowY(2)));
            rateValue = Stepper("Rate", RowY(2), bh, ctrlX, unpressed, pressed, font, textColor, settings.StepRate);

            Track(Label("Size", "TUNG SIZE", RowY(3)));
            sizeValue = Stepper("Size", RowY(3), bh, ctrlX, unpressed, pressed, font, textColor, settings.StepSize);

            countText = Track(Label("Count", "TUNGS: 0", RowY(4)));
            var clearBtn = BoardButton.Create(settingsPage, "Clear", new Vector2(bh * 3.2f, bh),
                new Vector3(ctrlX, RowY(4), 0f), unpressed, pressed, font, "CLEAR ALL", manager.ClearAll);
            Track(clearBtn.Label);

            statusText = Track(MakeText(settingsPage, "Status", font, "", new Vector3(0f, RowY(5), -0.002f),
                new Vector2(W * 0.88f, rowH * 0.6f), TextAlignmentOptions.Center, textColor));

            var backButton = BoardButton.Create(settingsPage, "Back", new Vector2(unit * 1.1f, unit * 0.9f), cornerPos,
                unpressed, pressed, font, "<b><</b>", () => SetPage(false));
            Track(backButton.Label);

            settingsPage.gameObject.SetActive(false);
            onSettings = false;
            RefreshValues();
        }

        private TextMeshPro Stepper(string id, float y, float bh, float cx, Material up, Material down,
            TMP_FontAsset font, Color textColor, Action<int> step)
        {
            float span = bh * 3.4f;
            var minus = BoardButton.Create(settingsPage, id + "Minus", new Vector2(bh, bh),
                new Vector3(cx - span * 0.5f, y, 0f), up, down, font, "<b>-</b>", () => step(-1));
            var plus = BoardButton.Create(settingsPage, id + "Plus", new Vector2(bh, bh),
                new Vector3(cx + span * 0.5f, y, 0f), up, down, font, "<b>+</b>", () => step(1));
            Track(minus.Label);
            Track(plus.Label);
            return Track(MakeText(settingsPage, id + "Value", font, "", new Vector3(cx, y, -0.002f),
                new Vector2(span - bh * 1.2f, bh * 0.7f), TextAlignmentOptions.Center, textColor));
        }

        private TextMeshPro Track(TextMeshPro t)
        {
            pageTexts.Add(t);
            pageTextAlpha.Add(t.color.a);
            return t;
        }

        internal static TextMeshPro MakeText(Transform parent, string name, TMP_FontAsset font, string text,
            Vector3 localPos, Vector2 size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject("TungTung_Text_" + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            var tmp = go.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font;
            tmp.rectTransform.sizeDelta = size;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.01f;
            tmp.fontSizeMax = 4f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.alignment = align;
            tmp.richText = true;
            tmp.color = color;
            tmp.text = text;
            tmp.renderer.shadowCastingMode = ShadowCastingMode.Off;
            return tmp;
        }

        private void SetPage(bool show)
        {
            if (show == onSettings || root == null) return;
            onSettings = show;
            transitionStart = Time.time;

            if (show) HideBoardText();
            else RestoreBoardText();
            settingsPage.gameObject.SetActive(show);
            openButton.gameObject.SetActive(!show);
            openCaption.gameObject.SetActive(!show);
            if (show) RefreshValues();
            AnimateTransition();
        }

        private void AnimateTransition()
        {
            float t = Mathf.Clamp01((Time.time - transitionStart) / FadeTime);
            float e = 1f - (1f - t) * (1f - t);
            Transform target = onSettings ? settingsPage : openButton.transform;
            target.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
            if (!onSettings)
            {
                openCaption.transform.localScale = target.localScale;
                return;
            }

            for (int i = 0; i < pageTexts.Count; i++)
            {
                if (pageTexts[i] == null) continue;
                Color c = pageTexts[i].color;
                float a = pageTextAlpha[i] * e;
                if (!Mathf.Approximately(c.a, a)) { c.a = a; pageTexts[i].color = c; }
            }
        }

        private void HideBoardText()
        {
            hiddenRenderers.Clear();
            disabledColliders.Clear();
            var seen = new HashSet<Renderer>();
            foreach (TextMeshPro t in Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || t.transform.IsChildOf(root)) continue;
                if (!t.name.StartsWith(HeaderName) && !t.name.StartsWith(BodyName)) continue;
                Renderer r = t.renderer;
                if (r != null && seen.Add(r)) hiddenRenderers.Add(new KeyValuePair<Renderer, bool>(r, r.forceRenderingOff));
            }
            foreach (Transform tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!tr.name.StartsWith("UtillaButton_")) continue;
                foreach (Renderer r in tr.GetComponentsInChildren<Renderer>())
                    if (seen.Add(r)) hiddenRenderers.Add(new KeyValuePair<Renderer, bool>(r, r.forceRenderingOff));
                foreach (Collider c in tr.GetComponentsInChildren<Collider>())
                {
                    disabledColliders.Add(new KeyValuePair<Collider, bool>(c, c.enabled));
                    c.enabled = false;
                }
            }
            foreach (var kv in hiddenRenderers) kv.Key.forceRenderingOff = true;
        }

        private void RestoreBoardText()
        {
            foreach (var kv in hiddenRenderers) if (kv.Key != null) kv.Key.forceRenderingOff = kv.Value;
            foreach (var kv in disabledColliders) if (kv.Key != null) kv.Key.enabled = kv.Value;
            hiddenRenderers.Clear();
            disabledColliders.Clear();
        }

        private void RefreshValues()
        {
            if (root == null) return;
            enabledBtn.SetOn(settings.Enabled.Value);
            enabledBtn.Label.text = settings.Enabled.Value ? "ON" : "OFF";
            rapidBtn.SetOn(settings.RapidFire.Value);
            rapidBtn.Label.text = settings.RapidFire.Value ? "ON" : "OFF";
            rateValue.text = $"{settings.SpawnRate.Value:0}/S";
            sizeValue.text = $"{settings.TungSize.Value:0.00}X";
            countText.text = $"TUNGS: {manager.Count}/{settings.MaxTungs.Value}";
            statusText.text = "STATUS: " + manager.Status + "\n<size=60%>EVERYONE WITH MONOSANDBOX CAN SEE THEM</size>";
        }

        private void Teardown()
        {
            RestoreBoardText();
            onSettings = false;
            pageTexts.Clear();
            pageTextAlpha.Clear();
            if (root != null) Destroy(root.gameObject);
            root = null;
            settingsPage = null;
            openButton = enabledBtn = rapidBtn = null;
            baseHeader = baseBody = null;
        }
    }
}
