using UnityEngine;

namespace FormCoach.App
{
    /// <summary>Simple world-space text panel (legacy TextMesh, no extra font assets needed).</summary>
    public sealed class InfoPanel : MonoBehaviour
    {
        TextMesh _title, _tip, _stats, _badge;
        Transform _background;

        public static InfoPanel Create(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("InfoPanel");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var p = go.AddComponent<InfoPanel>();
            p.Build();
            return p;
        }

        void Build()
        {
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.name = "Background";
            bg.transform.SetParent(transform, false);
            bg.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            bg.transform.localScale = new Vector3(1.45f, 0.46f, 1f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(shader);
            var c = new Color(0.06f, 0.09f, 0.13f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
            bg.GetComponent<Renderer>().sharedMaterial = m;
            _background = bg.transform;

            _title = MakeText("Title", new Vector3(-0.68f, 0.19f, 0f), 0.0092f, TextAnchor.UpperLeft, Color.white, FontStyle.Bold);
            _badge = MakeText("Badge", new Vector3(0.68f, -0.14f, 0f), 0.0075f, TextAnchor.UpperRight, new Color(1f, 0.78f, 0.2f), FontStyle.Bold);
            _tip = MakeText("Tip", new Vector3(-0.68f, 0.07f, 0f), 0.0085f, TextAnchor.UpperLeft, new Color(0.95f, 0.95f, 0.95f), FontStyle.Normal);
            _stats = MakeText("Stats", new Vector3(-0.68f, -0.14f, 0f), 0.0075f, TextAnchor.UpperLeft, new Color(0.7f, 0.78f, 0.86f), FontStyle.Normal);
        }

        TextMesh MakeText(string name, Vector3 pos, float size, TextAnchor anchor, Color color, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var t = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.font = font;
            t.fontSize = 64;
            t.characterSize = size;
            t.anchor = anchor;
            t.alignment = anchor == TextAnchor.UpperRight ? TextAlignment.Right : TextAlignment.Left;
            t.color = color;
            t.fontStyle = style;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return t;
        }

        public void Set(string title, string badge, string tip, Color tipColor, string stats)
        {
            _title.text = title;
            _badge.text = badge;
            _tip.text = Wrap(tip, 54);
            _tip.color = tipColor;
            _stats.text = stats;
        }

        static string Wrap(string s, int width)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= width) return s ?? string.Empty;
            var sb = new System.Text.StringBuilder();
            int line = 0;
            foreach (var word in s.Split(' '))
            {
                if (line + word.Length > width && line > 0) { sb.Append('\n'); line = 0; }
                if (line > 0) { sb.Append(' '); line++; }
                sb.Append(word);
                line += word.Length;
            }
            return sb.ToString();
        }
    }
}
