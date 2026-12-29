using FormCoach.PoseEngine;
using UnityEngine;
using NVec3 = System.Numerics.Vector3;

namespace FormCoach.App
{
    /// <summary>
    /// Draws one body: 17 joint spheres + bones, joints coloured by engine status (or translucent
    /// cyan when <see cref="isGhost"/> is set for the Personal Ghost overlay).
    /// Input frames use the contract space (+Y up, +Z toward the camera, right-handed);
    /// they are shown as the camera saw them, or mirrored (Spatial Mirror) when <see cref="mirror"/> is set.
    /// Feet are kept on the figure's floor, so hip-centred and floor-based data both stand correctly.
    /// </summary>
    public sealed class PoseFigure : MonoBehaviour
    {
        public bool mirror = true;
        public bool isGhost;
        public float jointRadius = 0.035f;
        public float boneRadius = 0.014f;

        public float LastLiftY { get; private set; }

        static readonly (CoreJoint a, CoreJoint b)[] Bones =
        {
            (CoreJoint.LeftShoulder, CoreJoint.RightShoulder),
            (CoreJoint.LeftShoulder, CoreJoint.LeftElbow), (CoreJoint.LeftElbow, CoreJoint.LeftWrist),
            (CoreJoint.RightShoulder, CoreJoint.RightElbow), (CoreJoint.RightElbow, CoreJoint.RightWrist),
            (CoreJoint.LeftShoulder, CoreJoint.LeftHip), (CoreJoint.RightShoulder, CoreJoint.RightHip),
            (CoreJoint.LeftHip, CoreJoint.RightHip),
            (CoreJoint.LeftHip, CoreJoint.LeftKnee), (CoreJoint.LeftKnee, CoreJoint.LeftAnkle),
            (CoreJoint.RightHip, CoreJoint.RightKnee), (CoreJoint.RightKnee, CoreJoint.RightAnkle),
            (CoreJoint.LeftAnkle, CoreJoint.LeftFootIndex), (CoreJoint.RightAnkle, CoreJoint.RightFootIndex),
            (CoreJoint.LeftAnkle, CoreJoint.LeftHeel), (CoreJoint.RightAnkle, CoreJoint.RightHeel),
        };

        public static readonly Color Green = new Color(0.20f, 0.85f, 0.45f);
        public static readonly Color Yellow = new Color(1.00f, 0.78f, 0.20f);
        public static readonly Color Red = new Color(0.95f, 0.25f, 0.25f);
        public static readonly Color Grey = new Color(0.55f, 0.57f, 0.60f);
        static readonly Color BoneColor = new Color(0.85f, 0.88f, 0.92f);
        static readonly Color GhostJointColor = new Color(0.25f, 0.88f, 1.00f, 0.42f);
        static readonly Color GhostBoneColor = new Color(0.35f, 0.88f, 1.00f, 0.30f);

        Transform[] _joints;
        Transform[] _bones;
        Renderer[] _jointRenderers;
        Renderer[] _boneRenderers;
        MaterialPropertyBlock _mpb;
        bool _builtGhost;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Start()
        {
            Build();
        }

        void Build()
        {
            if (_joints != null && _builtGhost == isGhost) return;
            if (_joints != null)
            {
                foreach (var t in _joints) if (t != null) Destroy(t.gameObject);
                foreach (var t in _bones) if (t != null) Destroy(t.gameObject);
            }
            _builtGhost = isGhost;
            _mpb = new MaterialPropertyBlock();
            var mat = CreateMaterial(isGhost);
            float jr = isGhost ? jointRadius * 0.78f : jointRadius;
            float br = isGhost ? boneRadius * 0.78f : boneRadius;

            _joints = new Transform[PoseFrame.CoreJointCount];
            _jointRenderers = new Renderer[PoseFrame.CoreJointCount];
            for (int i = 0; i < _joints.Length; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(s.GetComponent<Collider>());
                s.name = (isGhost ? "Ghost_" : "") + ((CoreJoint)i).ToString();
                s.transform.SetParent(transform, false);
                float r = (CoreJoint)i == CoreJoint.Nose ? jr * 2.6f : jr * 2f;
                s.transform.localScale = Vector3.one * r;
                var rend = s.GetComponent<Renderer>();
                rend.sharedMaterial = mat;
                if (isGhost)
                {
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    SetColor(rend, GhostJointColor);
                }
                _joints[i] = s.transform;
                _jointRenderers[i] = rend;
            }
            _bones = new Transform[Bones.Length];
            _boneRenderers = new Renderer[Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(c.GetComponent<Collider>());
                c.name = (isGhost ? "GhostBone_" : "Bone_") + $"{Bones[i].a}_{Bones[i].b}";
                c.transform.SetParent(transform, false);
                var rend = c.GetComponent<Renderer>();
                rend.sharedMaterial = mat;
                if (isGhost) rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SetColor(rend, isGhost ? GhostBoneColor : BoneColor);
                _bones[i] = c.transform;
                _boneRenderers[i] = rend;
            }
            boneRadius = br;
        }

        static Material CreateMaterial(bool ghost)
        {
            var shader = ghost
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
            var m = new Material(shader);
            if (ghost)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else if (m.HasProperty("_Smoothness"))
            {
                m.SetFloat("_Smoothness", 0.35f);
            }
            return m;
        }

        void SetColor(Renderer r, Color c)
        {
            _mpb.Clear();
            _mpb.SetColor(BaseColor, c);
            _mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>Local position of a contract-space point on this figure (before floor offset).</summary>
        Vector3 ToLocal(NVec3 p) => new Vector3(mirror ? -p.X : p.X, p.Y, -p.Z);

        public void Show(PoseFrame frame, JointStatus[] statuses)
        {
            if (frame == null) return;
            Build();
            float floor = float.MaxValue;
            foreach (var j in new[] { CoreJoint.LeftAnkle, CoreJoint.RightAnkle, CoreJoint.LeftHeel, CoreJoint.RightHeel, CoreJoint.LeftFootIndex, CoreJoint.RightFootIndex })
                floor = Mathf.Min(floor, frame[j].Position.Y);
            LastLiftY = -floor + jointRadius;
            var lift = new Vector3(0f, LastLiftY, 0f);

            for (int i = 0; i < _joints.Length; i++)
            {
                _joints[i].localPosition = ToLocal(frame.Joints[i].Position) + lift;
                if (!isGhost)
                {
                    var st = statuses != null && i < statuses.Length ? statuses[i] : JointStatus.Green;
                    SetColor(_jointRenderers[i], ColorFor(st));
                }
            }
            UpdateBones();
        }

        /// <summary>
        /// Renders a 17-joint GhostPose array using the live figure's floor lift so the
        /// ghost hips remain aligned identically to the user's hips.
        /// </summary>
        public void ShowPositions(NVec3[] positions, float liftY)
        {
            if (positions == null || positions.Length < PoseFrame.CoreJointCount) return;
            Build();
            LastLiftY = liftY;
            var lift = new Vector3(0f, liftY, 0f);
            for (int i = 0; i < _joints.Length; i++)
                _joints[i].localPosition = ToLocal(positions[i]) + lift;
            UpdateBones();
        }

        void UpdateBones()
        {
            for (int i = 0; i < Bones.Length; i++)
            {
                var a = _joints[(int)Bones[i].a].localPosition;
                var b = _joints[(int)Bones[i].b].localPosition;
                var t = _bones[i];
                var d = b - a;
                float len = d.magnitude;
                t.localPosition = (a + b) * 0.5f;
                t.localRotation = len > 1e-5f ? Quaternion.FromToRotation(Vector3.up, d / len) : Quaternion.identity;
                t.localScale = new Vector3(boneRadius * 2f, len * 0.5f, boneRadius * 2f);
            }
        }

        /// <summary>World position of a joint as currently drawn (for tips and arcs).</summary>
        public Vector3 JointWorld(CoreJoint j) => _joints[(int)j].position;

        /// <summary>Position of a joint as currently drawn, in this figure's local space.</summary>
        public Vector3 JointLocal(CoreJoint j) => _joints[(int)j].localPosition;

        public static Color ColorFor(JointStatus s)
        {
            switch (s)
            {
                case JointStatus.Yellow: return Yellow;
                case JointStatus.Red: return Red;
                case JointStatus.LowConfidence: return Grey;
                default: return Green;
            }
        }
    }
}
