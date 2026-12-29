using System.Collections.Generic;
using ByteDance.PICO.XR;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace FormCoach.Diagnostics
{
    // Phase 1/4 probe: do tracked hands and pinches reach the app in the emulator?
    // Reads BOTH paths and logs them (logcat tag "[HandProbe]"):
    //   native = PICO PXR_HandTracking API (what the PICO-native PXR_Hand prefabs use)
    //   xrh    = Unity XRHandSubsystem ("PICO Hands")
    // A test cube 0.45 m ahead turns yellow while a native pinch is active and green on index-tip poke.
    public class HandProbe : MonoBehaviour
    {
        const string Tag = "[HandProbe]";
        XRHandSubsystem _xrh;
        readonly bool[] _pinch = new bool[2];
        int _pinches, _pokes;
        bool _poking;
        float _nextLog;
        Renderer _cube;
        HandJointLocations _joints = new HandJointLocations();
        HandAimState _aim = new HandAimState();

        // Off by default in release builds so PokeTestCube is not spawned.
        // Enable with: adb shell touch /sdcard/Android/data/com.formcoach.app/files/handprobe
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!System.IO.File.Exists(System.IO.Path.Combine(Application.persistentDataPath, "handprobe")))
            {
                Debug.Log($"{Tag} disabled (no handprobe flag file)");
                return;
            }
            new GameObject("HandProbe").AddComponent<HandProbe>();
        }

        void Start()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PokeTestCube";
            go.transform.position = new Vector3(0.15f, 1.2f, 0.45f);
            go.transform.localScale = Vector3.one * 0.12f;
            _cube = go.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) _cube.material = new Material(shader);
            SetColor(Color.grey);
            Debug.Log($"{Tag} start activeInput={SafeActive()}");
        }

        void Update()
        {
            string native = "", xrh = "";
            bool anyPinch = false, anyPoke = false;
            var bounds = _cube.bounds;

            for (int i = 0; i < 2; i++)
            {
                var type = i == 0 ? HandType.HandLeft : HandType.HandRight;
                string side = i == 0 ? "L" : "R";
                bool gotAim = PXR_HandTracking.GetAimState(type, ref _aim);
                bool computed = gotAim && (_aim.aimStatus & HandAimStatus.AimComputed) != 0;
                bool pinch = computed && (_aim.aimStatus & HandAimStatus.AimIndexPinching) != 0;
                bool gotJoints = PXR_HandTracking.GetJointLocations(type, ref _joints);
                bool active = gotJoints && _joints.isActive != 0;

                if (pinch && !_pinch[i]) { _pinches++; Debug.Log($"{Tag} PINCH_START hand={side} (native)"); }
                if (!pinch && _pinch[i]) Debug.Log($"{Tag} PINCH_END hand={side} (native)");
                _pinch[i] = pinch;
                anyPinch |= pinch;

                string tip = "-";
                if (active && _joints.jointLocations != null && _joints.jointLocations.Length > (int)HandJoint.JointIndexTip)
                {
                    var p = _joints.jointLocations[(int)HandJoint.JointIndexTip].pose.Position.ToVector3();
                    tip = $"({p.x:0.00},{p.y:0.00},{p.z:0.00})";
                    if (bounds.Contains(p)) anyPoke = true;
                }
                native += $" {side}[aim={(gotAim ? (computed ? "ok" : "nc") : "x")} joints={(gotJoints ? (active ? "active" : "inactive") : "x")} pinch={pinch} tip={tip}]";
            }

            if (_xrh == null || !_xrh.running)
            {
                var list = new List<XRHandSubsystem>();
                SubsystemManager.GetSubsystems(list);
                _xrh = list.Find(s => s.running);
            }
            if (_xrh != null)
                xrh = $"L={(_xrh.leftHand.isTracked ? "tracked" : "lost")} R={(_xrh.rightHand.isTracked ? "tracked" : "lost")}";
            else xrh = "none";

            if (anyPoke && !_poking) { _pokes++; Debug.Log($"{Tag} POKE_START (native index tip)"); }
            _poking = anyPoke;
            SetColor(anyPoke ? Color.green : anyPinch ? Color.yellow : Color.grey);

            if (Time.unscaledTime >= _nextLog)
            {
                _nextLog = Time.unscaledTime + 2f;
                Debug.Log($"{Tag} active={SafeActive()} native:{native} | xrh:{xrh} | pinches={_pinches} pokes={_pokes}");
            }
        }

        static string SafeActive() { try { return PXR_HandTracking.GetActiveInputDevice().ToString(); } catch (System.Exception e) { return "err:" + e.GetType().Name; } }

        void SetColor(Color c)
        {
            var m = _cube.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
        }
    }
}
