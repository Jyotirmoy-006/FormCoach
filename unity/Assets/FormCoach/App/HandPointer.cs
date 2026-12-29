using ByteDance.PICO.XR;
using UnityEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Reads PICO hand aim rays (HandAimState.aimRayPose) and index pinch
    /// (HandAimStatus.AimIndexPinching) to hover and press MenuButton targets.
    /// </summary>
    public sealed class HandPointer : MonoBehaviour
    {
        const float RayLength = 4.5f;
        const float PinchCooldown = 0.28f;

        static readonly Color IdleRayColor = new Color(0.45f, 0.78f, 1.0f, 0.65f);
        static readonly Color HitRayColor = new Color(0.25f, 0.95f, 0.65f, 0.95f);

        sealed class HandBeam
        {
            public LineRenderer Line;
            public Transform Dot;
            public Renderer DotRenderer;
            public bool WasPinching;
            public float NextPinchTime;
            public MenuButton Hovered;
        }

        readonly HandBeam[] _beams = new HandBeam[2];
        HandAimState _aim = new HandAimState();
        AudioSource _audio;
        AudioClip _clickClip;
        MaterialPropertyBlock _mpb;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var rayMat = new Material(shader);
            var dotMat = new Material(shader);

            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "LeftHandRay" : "RightHandRay");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.startWidth = 0.0045f;
                lr.endWidth = 0.002f;
                lr.sharedMaterial = rayMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.enabled = false;

                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dot.GetComponent<Collider>());
                dot.name = i == 0 ? "LeftRayDot" : "RightRayDot";
                dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * 0.018f;
                var dotRend = dot.GetComponent<Renderer>();
                dotRend.sharedMaterial = dotMat;
                dot.SetActive(false);

                _beams[i] = new HandBeam { Line = lr, Dot = dot.transform, DotRenderer = dotRend };
            }

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.volume = 0.25f;
            _clickClip = CreateClickClip();
        }

        void Update()
        {
            Transform trackingOrigin = Camera.main != null && Camera.main.transform.parent != null
                ? Camera.main.transform.parent
                : null;

            MenuButton[] prevHovered = { _beams[0].Hovered, _beams[1].Hovered };

            for (int i = 0; i < 2; i++)
            {
                var beam = _beams[i];
                beam.Hovered = null;

                var hand = i == 0 ? HandType.HandLeft : HandType.HandRight;
                bool ok = false;
                try { ok = PXR_HandTracking.GetAimState(hand, ref _aim); }
                catch (System.Exception) { ok = false; }

                bool computed = ok && (_aim.aimStatus & HandAimStatus.AimComputed) != 0;
                if (!computed)
                {
                    beam.Line.enabled = false;
                    beam.Dot.gameObject.SetActive(false);
                    beam.WasPinching = false;
                    continue;
                }

                Vector3 localPos = _aim.aimRayPose.Position.ToVector3();
                Quaternion localRot = _aim.aimRayPose.Orientation.ToQuat();
                Vector3 rayOrigin = trackingOrigin != null ? trackingOrigin.TransformPoint(localPos) : localPos;
                Vector3 rayDir = trackingOrigin != null
                    ? trackingOrigin.TransformDirection(localRot * Vector3.forward)
                    : (localRot * Vector3.forward);
                if (rayDir.sqrMagnitude < 1e-6f) rayDir = Vector3.forward;
                rayDir.Normalize();

                bool hitButton = Physics.Raycast(rayOrigin, rayDir, out RaycastHit hit, RayLength);
                MenuButton btn = hitButton ? hit.collider.GetComponent<MenuButton>() : null;
                Vector3 endPos = btn != null ? hit.point : rayOrigin + rayDir * RayLength;

                beam.Line.enabled = true;
                beam.Line.SetPosition(0, rayOrigin);
                beam.Line.SetPosition(1, endPos);
                Color rayCol = btn != null ? HitRayColor : IdleRayColor;
                beam.Line.startColor = rayCol;
                beam.Line.endColor = rayCol;
                _mpb.Clear();
                _mpb.SetColor(BaseColor, rayCol);
                _mpb.SetColor(ColorId, rayCol);
                beam.Line.SetPropertyBlock(_mpb);

                if (btn != null)
                {
                    beam.Hovered = btn;
                    beam.Dot.gameObject.SetActive(true);
                    beam.Dot.position = hit.point - rayDir * 0.005f;
                    _mpb.Clear();
                    _mpb.SetColor(BaseColor, HitRayColor);
                    _mpb.SetColor(ColorId, HitRayColor);
                    beam.DotRenderer.SetPropertyBlock(_mpb);
                }
                else
                {
                    beam.Dot.gameObject.SetActive(false);
                }

                bool pinch = (_aim.aimStatus & HandAimStatus.AimIndexPinching) != 0;
                if (pinch && !beam.WasPinching)
                {
                    Debug.Log($"[FormCoach] hand={(i == 0 ? "L" : "R")} rayOrigin={rayOrigin:F2} rayDir={rayDir:F2} hit={(btn != null ? btn.LabelText : "none")}");
                    if (btn != null && Time.unscaledTime >= beam.NextPinchTime)
                    {
                        beam.NextPinchTime = Time.unscaledTime + PinchCooldown;
                        if (_audio != null && _clickClip != null) _audio.PlayOneShot(_clickClip);
                        Debug.Log($"[FormCoach] menu pinch={btn.LabelText} hand={(i == 0 ? "L" : "R")}");
                        btn.Press();
                    }
                }
                beam.WasPinching = pinch;
            }

            // Update hover state across both hands cleanly.
            for (int i = 0; i < 2; i++)
            {
                var prev = prevHovered[i];
                if (prev != null && prev != _beams[0].Hovered && prev != _beams[1].Hovered)
                    prev.SetHovered(false);
            }
            for (int i = 0; i < 2; i++)
            {
                var cur = _beams[i].Hovered;
                if (cur != null) cur.SetHovered(true);
            }
        }

        static AudioClip CreateClickClip()
        {
            const int sampleRate = 44100;
            const float duration = 0.045f;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = 1f - (float)i / samples;
                data[i] = 0.35f * env * env * Mathf.Sin(2f * Mathf.PI * 1050f * t);
            }
            var clip = AudioClip.Create("MenuClick", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
