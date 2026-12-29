using System;
using UnityEngine;

namespace FormCoach.App
{
    public enum AppMode
    {
        AutoDemo,
        Simulator,
        RecordedClip,
        LiveBridge
    }

    public sealed class MenuButton : MonoBehaviour
    {
        Renderer _bg;
        TextMesh _label;
        MaterialPropertyBlock _mpb;
        Action _onPress;
        bool _hovered;
        bool _selected;

        static readonly Color NormalColor = new Color(0.14f, 0.19f, 0.26f, 1f);
        static readonly Color HoverColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        static readonly Color SelectedColor = new Color(0.14f, 0.50f, 0.33f, 1f);
        static readonly Color SelectedHoverColor = new Color(0.20f, 0.65f, 0.43f, 1f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public string LabelText => _label != null ? _label.text : name;

        public static MenuButton Create(Transform parent, string name, string text, Vector3 localPos, Vector2 size, float fontScale, Material mat, Font font, Action onPress)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Btn_" + name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            // Replace MeshCollider with a slightly thicker BoxCollider for forgiving ray hits.
            var mc = go.GetComponent<MeshCollider>();
            if (mc != null) Destroy(mc);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, 1f, 0.08f);

            var rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = mat;

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(parent, false);
            lblGo.transform.localPosition = new Vector3(localPos.x, localPos.y, localPos.z - 0.008f);
            var tm = lblGo.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = fontScale;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tm.fontStyle = FontStyle.Bold;
            tm.text = text;
            lblGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            var btn = go.AddComponent<MenuButton>();
            btn._bg = rend;
            btn._label = tm;
            btn._mpb = new MaterialPropertyBlock();
            btn._onPress = onPress;
            btn.RefreshColor();
            return btn;
        }

        public void SetText(string text)
        {
            if (_label != null) _label.text = text;
        }

        public void SetHovered(bool hovered)
        {
            if (_hovered == hovered) return;
            _hovered = hovered;
            RefreshColor();
        }

        public void SetSelected(bool selected)
        {
            if (_selected == selected) return;
            _selected = selected;
            RefreshColor();
        }

        public void Press() => _onPress?.Invoke();

        void RefreshColor()
        {
            if (_bg == null) return;
            Color c = _selected
                ? (_hovered ? SelectedHoverColor : SelectedColor)
                : (_hovered ? HoverColor : NormalColor);
            _mpb.Clear();
            _mpb.SetColor(BaseColor, c);
            _mpb.SetColor(ColorId, c);
            _bg.SetPropertyBlock(_mpb);
        }
    }

    /// <summary>
    /// World-space hand-pointer menu for selecting Mode (Demo / Simulator / Clip)
    /// and Pose (Squat / Warrior II / Tree).
    /// </summary>
    public sealed class SpatialMenu : MonoBehaviour
    {
        public event Action<AppMode> OnModeSelected;
        public event Action<string> OnPoseSelected;
        public event Action OnSimFormCycle;
        public event Action OnGhostToggle;
        public event Action OnReplayToggle;

        MenuButton _btnDemo, _btnSim, _btnClip, _btnLive;
        MenuButton _btnSquat, _btnWarrior, _btnTree;
        MenuButton _btnSimForm, _btnGhost, _btnReplay;
        TextMesh _status;

        public static SpatialMenu Create(Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var go = new GameObject("SpatialMenu");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var menu = go.AddComponent<SpatialMenu>();
            menu.Build();
            return menu;
        }

        void Build()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var panelMat = new Material(shader);
            var bgColor = new Color(0.06f, 0.09f, 0.13f, 1f);
            if (panelMat.HasProperty("_BaseColor")) panelMat.SetColor("_BaseColor", bgColor);
            else panelMat.color = bgColor;

            var btnMat = new Material(shader);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.name = "MenuBackground";
            bg.transform.SetParent(transform, false);
            bg.transform.localPosition = new Vector3(0f, -0.085f, 0.01f);
            bg.transform.localScale = new Vector3(0.68f, 0.84f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = panelMat;

            MakeLabel("Header", "CONTROLS  (Pinch to select)", new Vector3(0f, 0.27f, 0f), 0.0055f, new Color(0.85f, 0.90f, 0.96f), FontStyle.Bold, font);
            MakeLabel("ModeHeader", "INPUT MODE", new Vector3(-0.30f, 0.19f, 0f), 0.0042f, new Color(0.65f, 0.74f, 0.85f), FontStyle.Bold, font, TextAnchor.MiddleLeft);

            float bw4 = 0.140f, bh = 0.085f;
            _btnDemo = MenuButton.Create(transform, "Mode_Demo", "Demo", new Vector3(-0.2325f, 0.12f, 0f), new Vector2(bw4, bh), 0.0046f, btnMat, font, () => OnModeSelected?.Invoke(AppMode.AutoDemo));
            _btnSim = MenuButton.Create(transform, "Mode_Sim", "Sim", new Vector3(-0.0775f, 0.12f, 0f), new Vector2(bw4, bh), 0.0046f, btnMat, font, () => OnModeSelected?.Invoke(AppMode.Simulator));
            _btnClip = MenuButton.Create(transform, "Mode_Clip", "Clip", new Vector3(0.0775f, 0.12f, 0f), new Vector2(bw4, bh), 0.0046f, btnMat, font, () => OnModeSelected?.Invoke(AppMode.RecordedClip));
            _btnLive = MenuButton.Create(transform, "Mode_Live", "Live", new Vector3(0.2325f, 0.12f, 0f), new Vector2(bw4, bh), 0.0046f, btnMat, font, () => OnModeSelected?.Invoke(AppMode.LiveBridge));

            float bw = 0.19f;
            MakeLabel("PoseHeader", "EXERCISE", new Vector3(-0.30f, 0.038f, -0.004f), 0.0042f, new Color(0.65f, 0.74f, 0.85f), FontStyle.Bold, font, TextAnchor.MiddleLeft);
            _btnSquat = MenuButton.Create(transform, "Pose_Squat", "Squat", new Vector3(-0.21f, -0.04f, 0f), new Vector2(bw, bh), 0.0048f, btnMat, font, () => OnPoseSelected?.Invoke("squat"));
            _btnWarrior = MenuButton.Create(transform, "Pose_Warrior2", "Warrior II", new Vector3(0f, -0.04f, 0f), new Vector2(bw, bh), 0.0045f, btnMat, font, () => OnPoseSelected?.Invoke("warrior2"));
            _btnTree = MenuButton.Create(transform, "Pose_Tree", "Tree", new Vector3(0.21f, -0.04f, 0f), new Vector2(bw, bh), 0.0048f, btnMat, font, () => OnPoseSelected?.Invoke("tree"));

            _btnSimForm = MenuButton.Create(transform, "SimForm", "Sim Form: Auto", new Vector3(0f, -0.165f, 0f), new Vector2(0.61f, 0.078f), 0.0046f, btnMat, font, () => OnSimFormCycle?.Invoke());
            _btnGhost = MenuButton.Create(transform, "Ghost", "Personal Ghost: On", new Vector3(0f, -0.26f, 0f), new Vector2(0.61f, 0.078f), 0.0046f, btnMat, font, () => OnGhostToggle?.Invoke());
            _btnReplay = MenuButton.Create(transform, "Replay", "Worst Replay: Off", new Vector3(0f, -0.355f, 0f), new Vector2(0.61f, 0.078f), 0.0046f, btnMat, font, () => OnReplayToggle?.Invoke());
            _status = MakeLabel("Status", "Auto Demo (default)", new Vector3(0f, -0.445f, 0f), 0.0042f, new Color(0.70f, 0.80f, 0.88f), FontStyle.Normal, font);
        }

        TextMesh MakeLabel(string name, string text, Vector3 pos, float size, Color color, FontStyle style, Font font, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
            tm.color = color;
            tm.fontStyle = style;
            tm.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        public void SetState(AppMode mode, string pose, string simFormLabel, bool ghostOn, bool replayOn, bool hasWorst, string statusText)
        {
            _btnDemo.SetSelected(mode == AppMode.AutoDemo);
            _btnSim.SetSelected(mode == AppMode.Simulator);
            _btnClip.SetSelected(mode == AppMode.RecordedClip);
            _btnLive.SetSelected(mode == AppMode.LiveBridge);

            _btnSquat.SetSelected(pose == "squat");
            _btnWarrior.SetSelected(pose == "warrior2");
            _btnTree.SetSelected(pose == "tree");

            _btnSimForm.SetText(simFormLabel);
            _btnGhost.SetSelected(ghostOn);
            _btnGhost.SetText(ghostOn ? "Personal Ghost: On" : "Personal Ghost: Off");
            _btnReplay.SetSelected(replayOn);
            _btnReplay.SetText(replayOn ? "Worst Replay: On" : (hasWorst ? "Worst Replay: Ready" : "Worst Replay: --"));
            _status.text = statusText;
        }
    }
}
