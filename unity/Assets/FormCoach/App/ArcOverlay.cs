using FormCoach.PoseEngine;
using UnityEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Angle arc for ONE check (the active tip), drawn on a <see cref="PoseFigure"/> in its local space.
    ///   inner ring: target range (green) with yellow margin bands on both sides
    ///   outer ring: the gap from the current angle to the nearest target edge (red / yellow) = the correction
    ///   white needle: the current angle
    ///   label: "148° → 82-108°"
    /// Supported metrics: joint_angle, axis_tilt, arm_level, hip_level. Others only highlight the anchor joint.
    /// </summary>
    public sealed class ArcOverlay : MonoBehaviour
    {
        const float R0 = 0.09f, R1 = 0.14f, GapR0 = 0.147f, GapR1 = 0.178f, NeedleR = 0.20f;
        static readonly Color TargetColor = new Color(0.16f, 0.62f, 0.34f);
        static readonly Color MarginColor = new Color(0.62f, 0.50f, 0.14f);
        static readonly Color NeedleColor = new Color(0.96f, 0.97f, 1f);

        PoseFigure _figure;
        Sector _marginLow, _target, _marginHigh, _gap, _needle;
        TextMesh _label;
        Transform _halo;
        MaterialPropertyBlock _mpb;

        sealed class Sector
        {
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public GameObject Go;
        }

        public static ArcOverlay Attach(PoseFigure figure)
        {
            var go = new GameObject("ArcOverlay");
            go.transform.SetParent(figure.transform, false);
            var o = go.AddComponent<ArcOverlay>();
            o._figure = figure;
            o.Build();
            return o;
        }

        void Build()
        {
            _mpb = new MaterialPropertyBlock();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            _marginLow = MakeSector("MarginLow", mat, MarginColor);
            _target = MakeSector("Target", mat, TargetColor);
            _marginHigh = MakeSector("MarginHigh", mat, MarginColor);
            _gap = MakeSector("Gap", mat, PoseFigure.Red);
            _needle = MakeSector("Needle", mat, NeedleColor);

            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(halo.GetComponent<Collider>());
            halo.name = "Halo";
            halo.transform.SetParent(transform, false);
            halo.GetComponent<Renderer>().sharedMaterial = mat;
            _halo = halo.transform;

            var lg = new GameObject("ArcLabel");
            lg.transform.SetParent(transform, false);
            _label = lg.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.font = font;
            _label.fontSize = 64;
            _label.characterSize = 0.007f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.fontStyle = FontStyle.Bold;
            lg.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            Hide();
        }

        Sector MakeSector(string name, Material mat, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetColor(r, color);
            return new Sector { Mesh = mesh, Renderer = r, Go = go };
        }

        void SetColor(Renderer r, Color c)
        {
            _mpb.Clear();
            _mpb.SetColor("_BaseColor", c);
            _mpb.SetColor("_Color", c);
            r.SetPropertyBlock(_mpb);
        }

        public void Hide()
        {
            foreach (var s in new[] { _marginLow, _target, _marginHigh, _gap, _needle }) s.Go.SetActive(false);
            _halo.gameObject.SetActive(false);
            _label.gameObject.SetActive(false);
        }

        /// <summary>Show the arc for an evaluated check. <paramref name="check"/> supplies metric and axis.</summary>
        public void Show(JointEvaluation e, RuleCheck check)
        {
            if (e == null || check == null || e.Status == JointStatus.LowConfidence) { Hide(); return; }

            Vector3 center, u, w;
            if (!Frame(e, check, out center, out u, out w))
            {
                ShowHaloOnly(e);
                return;
            }

            // Plane of the arc: from u (0 deg) toward w (measured).
            var n = Vector3.Cross(u, w);
            if (n.sqrMagnitude < 1e-6f)
            {
                // u and w (almost) parallel: pick a sensible plane (sagittal for leans, frontal for limbs).
                var fallback = check.Metric == "axis_tilt" ? Vector3.right : Vector3.forward;
                n = Vector3.Cross(u, fallback);
                if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(u, Vector3.up);
            }
            n.Normalize();

            // If the arc plane is seen nearly edge-on (e.g. a knee bending forward, viewed from the front),
            // the arc would be invisible: highlight the joint instead. The side view shows the full arc.
            var cam = Camera.main;
            if (cam != null)
            {
                var worldN = transform.TransformDirection(n).normalized;
                var toCam = (cam.transform.position - transform.TransformPoint(center)).normalized;
                if (Mathf.Abs(Vector3.Dot(worldN, toCam)) < 0.35f) { ShowHaloOnly(e); return; }
            }

            var v = Vector3.Cross(n, u).normalized;

            float measured = e.MeasuredDeg;
            float lo = e.TargetMin, hi = e.TargetMax, m = e.Margin;

            BuildSector(_marginLow, center, u, v, R0, R1, Mathf.Max(0f, lo - m), lo);
            BuildSector(_target, center, u, v, R0, R1, lo, hi);
            BuildSector(_marginHigh, center, u, v, R0, R1, hi, Mathf.Min(180f, hi + m));

            bool outside = measured < lo || measured > hi;
            if (outside)
            {
                float edge = measured < lo ? lo : hi;
                BuildSector(_gap, center, u, v, GapR0, GapR1, Mathf.Min(measured, edge), Mathf.Max(measured, edge));
                SetColor(_gap.Renderer, PoseFigure.ColorFor(e.Status == JointStatus.Green ? JointStatus.Yellow : e.Status));
                _gap.Go.SetActive(true);
            }
            else _gap.Go.SetActive(false);

            BuildSector(_needle, center, u, v, 0f, NeedleR, measured - 0.9f, measured + 0.9f);
            foreach (var s in new[] { _marginLow, _target, _marginHigh, _needle }) s.Go.SetActive(true);
            _halo.gameObject.SetActive(false);

            float mid = (Mathf.Clamp(measured, 0f, 180f) + (lo + hi) * 0.5f) * 0.5f * Mathf.Deg2Rad;
            var labelDir = (Mathf.Cos(mid) * u + Mathf.Sin(mid) * v).normalized;
            PlaceLabel(center + labelDir * (NeedleR + 0.07f), $"{measured:0}°  →  {lo:0}–{hi:0}°", e.Status);
        }

        bool Frame(JointEvaluation e, RuleCheck check, out Vector3 center, out Vector3 u, out Vector3 w)
        {
            center = u = w = Vector3.zero;
            var j = e.Joints;
            switch (check.Metric)
            {
                case "joint_angle":
                    if (j.Length < 3) return false;
                    center = P(j[1]);
                    u = (P(j[0]) - center).normalized;
                    w = (P(j[2]) - center).normalized;
                    return u.sqrMagnitude > 0 && w.sqrMagnitude > 0;

                case "axis_tilt":
                {
                    if (j.Length < 2) return false;
                    var a = IsHip(j[0]) ? Mid(CoreJoint.LeftHip, CoreJoint.RightHip) : P(j[0]);
                    var b = IsShoulder(j[1]) ? Mid(CoreJoint.LeftShoulder, CoreJoint.RightShoulder) : P(j[1]);
                    var s = (b - a).normalized;
                    var axis = check.Axis == "horizontal" ? Vector3.right : check.Axis == "forward" ? Vector3.forward : Vector3.up;
                    if (Vector3.Dot(s, axis) < 0f) s = -s; // engine folds the angle to 0..90
                    center = a; u = axis; w = s;
                    return s.sqrMagnitude > 0;
                }

                case "arm_level":
                case "hip_level":
                {
                    if (j.Length < 2) return false;
                    var a = P(j[0]); var b = P(j[1]);
                    var s = (b - a).normalized;
                    var h = new Vector3(s.x, 0f, s.z);
                    if (h.sqrMagnitude < 1e-4f) return false;
                    center = (a + b) * 0.5f; u = h.normalized; w = s;
                    return true;
                }
                default:
                    return false;
            }
        }

        void ShowHaloOnly(JointEvaluation e)
        {
            foreach (var s in new[] { _marginLow, _target, _marginHigh, _gap, _needle }) s.Go.SetActive(false);
            var p = P(e.AnchorJoint);
            _halo.localPosition = p;
            _halo.localScale = Vector3.one * 0.11f;
            SetColor(_halo.GetComponent<Renderer>(), PoseFigure.ColorFor(e.Status));
            _halo.gameObject.SetActive(true);
            PlaceLabel(p + new Vector3(0f, 0.16f, 0f), $"{e.MeasuredDeg:0}°  →  {e.TargetMin:0}–{e.TargetMax:0}°", e.Status);
        }

        void PlaceLabel(Vector3 localPos, string text, JointStatus status)
        {
            _label.transform.localPosition = localPos;
            _label.text = text;
            _label.color = PoseFigure.ColorFor(status == JointStatus.Green ? JointStatus.Green : status);
            var cam = Camera.main;
            if (cam != null)
                _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - cam.transform.position, Vector3.up);
            // Same readable size on the full-size and the scaled-down side figure.
            var parentScale = transform.lossyScale.x;
            _label.transform.localScale = Vector3.one / Mathf.Max(0.05f, parentScale);
            _label.gameObject.SetActive(true);
        }

        Vector3 P(CoreJoint j) => _figure.JointLocal(j);
        Vector3 Mid(CoreJoint a, CoreJoint b) => (P(a) + P(b)) * 0.5f;
        static bool IsHip(CoreJoint j) => j == CoreJoint.LeftHip || j == CoreJoint.RightHip;
        static bool IsShoulder(CoreJoint j) => j == CoreJoint.LeftShoulder || j == CoreJoint.RightShoulder;

        /// <summary>Flat ring sector in the (u, v) plane, double-sided, angles in degrees from u toward v.</summary>
        static void BuildSector(Sector s, Vector3 c, Vector3 u, Vector3 v, float r0, float r1, float a0, float a1)
        {
            if (a1 < a0) { var t = a0; a0 = a1; a1 = t; }
            int segs = Mathf.Clamp(Mathf.CeilToInt((a1 - a0) / 4f), 1, 48);
            var verts = new Vector3[(segs + 1) * 2];
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)segs) * Mathf.Deg2Rad;
                var d = Mathf.Cos(a) * u + Mathf.Sin(a) * v;
                verts[i * 2] = c + d * r0;
                verts[i * 2 + 1] = c + d * r1;
            }
            var tris = new int[segs * 12];
            for (int i = 0, k = 0; i < segs; i++)
            {
                int a = i * 2, b = a + 1, cc = a + 2, d = a + 3;
                tris[k++] = a; tris[k++] = b; tris[k++] = cc;
                tris[k++] = cc; tris[k++] = b; tris[k++] = d;
                tris[k++] = a; tris[k++] = cc; tris[k++] = b; // back face
                tris[k++] = cc; tris[k++] = d; tris[k++] = b;
            }
            s.Mesh.Clear();
            s.Mesh.vertices = verts;
            s.Mesh.triangles = tris;
            s.Mesh.RecalculateBounds();
        }
    }
}
