using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace FormCoach.Diagnostics
{
    // Phase 1 probe: do tracked hand joints and pinches reach the app in the emulator?
    // Logs to logcat with tag "[HandProbe]". Also shows a test cube 0.45 m ahead:
    // it turns green while either index fingertip touches it (poke) and yellow while pinching.
    public class HandProbe : MonoBehaviour
    {
        const string Tag = "[HandProbe]";
        const float PinchOn = 0.02f, PinchOff = 0.035f; // metres, with hysteresis
        XRHandSubsystem _hands;
        readonly bool[] _pinching = new bool[2];
        int _pinchCount, _pokeCount;
        bool _poking;
        float _nextLog;
        Renderer _cube;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("HandProbe").AddComponent<HandProbe>();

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
        }

        void Update()
        {
            if (_hands == null || !_hands.running)
            {
                var list = new List<XRHandSubsystem>();
                SubsystemManager.GetSubsystems(list);
                _hands = list.Find(s => s.running);
                if (_hands == null) { LogEvery($"no running XRHandSubsystem (found {list.Count})"); return; }
                Debug.Log($"{Tag} subsystem={_hands.subsystemDescriptor.id}");
            }

            bool anyPinch = false, anyPoke = false;
            var cubeBounds = _cube.bounds;
            string state = "";
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? _hands.leftHand : _hands.rightHand;
                string side = i == 0 ? "L" : "R";
                if (!hand.isTracked) { state += $" {side}=lost"; _pinching[i] = false; continue; }

                if (hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb) &&
                    hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var index))
                {
                    float d = Vector3.Distance(thumb.position, index.position);
                    bool was = _pinching[i];
                    _pinching[i] = was ? d < PinchOff : d < PinchOn;
                    if (_pinching[i] && !was) { _pinchCount++; Debug.Log($"{Tag} PINCH_START hand={side} d={d * 100:0.0}cm"); }
                    if (!_pinching[i] && was) Debug.Log($"{Tag} PINCH_END hand={side}");
                    anyPinch |= _pinching[i];
                    // Hand joint poses are relative to the XR origin; the origin sits at world zero here.
                    if (cubeBounds.Contains(index.position)) anyPoke = true;
                    state += $" {side}=ok pinch={d * 100:0.0}cm tip=({index.position.x:0.00},{index.position.y:0.00},{index.position.z:0.00})";
                }
                else state += $" {side}=tracked-no-joints";
            }

            if (anyPoke && !_poking) { _pokeCount++; Debug.Log($"{Tag} POKE_START"); }
            _poking = anyPoke;
            SetColor(anyPoke ? Color.green : anyPinch ? Color.yellow : Color.grey);
            LogEvery($"{state.Trim()} pinches={_pinchCount} pokes={_pokeCount}");
        }

        void LogEvery(string msg)
        {
            if (Time.unscaledTime < _nextLog) return;
            _nextLog = Time.unscaledTime + 2f;
            Debug.Log($"{Tag} {msg}");
        }

        void SetColor(Color c)
        {
            var m = _cube.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
        }
    }
}
