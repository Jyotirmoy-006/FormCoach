using FormCoach.PoseEngine;
using UnityEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Renders a 3D correction arrow anchored to the active tip's joint in the figure's
    /// local space using <see cref="JointEvaluation.ArrowDirection"/>.
    /// </summary>
    public sealed class ArrowOverlay : MonoBehaviour
    {
        const float AnchorOffset = 0.085f;
        const float BaseLength = 0.24f;

        PoseFigure _figure;
        Transform _arrow;
        Renderer _renderer;
        MaterialPropertyBlock _mpb;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public static ArrowOverlay Attach(PoseFigure figure)
        {
            var go = new GameObject("ArrowOverlay");
            go.transform.SetParent(figure.transform, false);
            var o = go.AddComponent<ArrowOverlay>();
            o._figure = figure;
            o.Build();
            return o;
        }

        void Build()
        {
            _mpb = new MaterialPropertyBlock();
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");
            var mat = new Material(shader);

            var go = new GameObject("ArrowMesh");
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildArrowMesh();
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = mat;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _arrow = go.transform;
            Hide();
        }

        public void Hide()
        {
            if (_arrow != null) _arrow.gameObject.SetActive(false);
        }

        public void Show(JointEvaluation e)
        {
            if (e == null || !e.ArrowDirection.HasValue || e.Status == JointStatus.Green || e.Status == JointStatus.LowConfidence)
            {
                Hide();
                return;
            }

            var d = e.ArrowDirection.Value;
            Vector3 localDir = new Vector3(_figure.mirror ? -d.X : d.X, d.Y, -d.Z);
            if (localDir.sqrMagnitude < 1e-6f)
            {
                Hide();
                return;
            }
            localDir.Normalize();

            Vector3 origin = _figure.JointLocal(e.AnchorJoint) + localDir * AnchorOffset;
            float pulse = 1f + 0.10f * Mathf.Sin(Time.unscaledTime * 5.5f);

            _arrow.localPosition = origin;
            _arrow.localRotation = Quaternion.FromToRotation(Vector3.up, localDir);
            _arrow.localScale = new Vector3(1f, pulse, 1f);

            Color col = PoseFigure.ColorFor(e.Status);
            _mpb.Clear();
            _mpb.SetColor(BaseColor, col);
            _mpb.SetColor(ColorId, col);
            _renderer.SetPropertyBlock(_mpb);
            _arrow.gameObject.SetActive(true);
        }

        /// <summary>Builds a unit-height (Y = 0..BaseLength) shaft + cone arrow mesh.</summary>
        static Mesh BuildArrowMesh()
        {
            const int sides = 10;
            const float shaftR = 0.013f;
            const float headR = 0.036f;
            float shaftLen = BaseLength * 0.62f;

            var verts = new Vector3[sides * 3 + 2];
            var tris = new int[sides * 12];

            // Ring 0 (y=0, shaftR), Ring 1 (y=shaftLen, shaftR),
            // Ring 2 (y=shaftLen, headR), Tip (y=BaseLength)
            for (int i = 0; i < sides; i++)
            {
                float a = i * (2f * Mathf.PI / sides);
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i] = new Vector3(c * shaftR, 0f, s * shaftR);
                verts[sides + i] = new Vector3(c * shaftR, shaftLen, s * shaftR);
                verts[sides * 2 + i] = new Vector3(c * headR, shaftLen, s * headR);
            }
            int tipIdx = sides * 3;
            int botCenterIdx = sides * 3 + 1;
            verts[tipIdx] = new Vector3(0f, BaseLength, 0f);
            verts[botCenterIdx] = Vector3.zero;

            int k = 0;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                // Shaft quad
                tris[k++] = i; tris[k++] = sides + i; tris[k++] = next;
                tris[k++] = next; tris[k++] = sides + i; tris[k++] = sides + next;
                // Head cone
                tris[k++] = sides * 2 + i; tris[k++] = tipIdx; tris[k++] = sides * 2 + next;
                // Head underside + bottom cap
                tris[k++] = sides * 2 + next; tris[k++] = botCenterIdx; tris[k++] = sides * 2 + i;
            }

            var mesh = new Mesh { name = "CorrectionArrow" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
