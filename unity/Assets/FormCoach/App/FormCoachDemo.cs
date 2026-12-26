using System.Collections.Generic;
using FormCoach.PoseEngine;
using UnityEngine;
using Engine = FormCoach.PoseEngine.PoseEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Auto-playing demo: the Simulator input runs a scripted programme (good form, then common
    /// mistakes) through the real pose engine, and the result is shown on a Spatial Mirror figure.
    /// Needs no input at all, so it doubles as the judge-safe fallback mode.
    /// Logs one summary line per second to logcat with tag "[FormCoach]".
    /// </summary>
    public sealed class FormCoachDemo : MonoBehaviour
    {
        sealed class Segment
        {
            public string Pose;
            public string Label;
            public float Seconds;
            public System.Action<SimulatorSettings, float> Drive; // (settings, secondsIntoSegment)
        }

        RuleLibrary _rules;
        PoseFigure _figure;
        PoseFigure _sideFigure;
        ArcOverlay _arc, _sideArc;
        InfoPanel _panel;
        VoiceCoach _voice;
        Engine _engine;
        readonly List<Segment> _program = new List<Segment>();
        readonly SimulatorSettings _sim = new SimulatorSettings();
        int _segment = -1;
        float _segmentStart;
        float _nextLog;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("FormCoachDemo").AddComponent<FormCoachDemo>();

        void Start()
        {
            _rules = RuleLibrary.Load();
            BuildProgram();

            var stage = new GameObject("Stage").transform;
            stage.position = new Vector3(0f, 0f, 2.2f);

            _figure = new GameObject("MirrorFigure").AddComponent<PoseFigure>();
            _figure.transform.SetParent(stage, false);
            _figure.mirror = true;

            // Side view: the same body turned 90 degrees, smaller, to the right of the mirror figure.
            // Squat depth and torso lean are only visible from the side.
            var side = new GameObject("SideView").transform;
            side.SetParent(stage, false);
            side.localPosition = new Vector3(1.05f, 0.35f, 0f);
            side.localRotation = Quaternion.Euler(0f, -90f, 0f);
            side.localScale = Vector3.one * 0.55f;
            _sideFigure = new GameObject("SideFigure").AddComponent<PoseFigure>();
            _sideFigure.transform.SetParent(side, false);
            _sideFigure.mirror = true;
            var label = new GameObject("SideLabel").AddComponent<TextMesh>();
            label.transform.SetParent(stage, false);
            label.transform.localPosition = new Vector3(1.05f, 0.25f, 0f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = font; label.fontSize = 64; label.characterSize = 0.006f;
            label.anchor = TextAnchor.UpperCenter; label.color = new Color(0.75f, 0.8f, 0.88f);
            label.text = "SIDE VIEW";
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            _arc = ArcOverlay.Attach(_figure);
            _sideArc = ArcOverlay.Attach(_sideFigure);

            _panel = InfoPanel.Create(stage, new Vector3(0f, 2.15f, 0f));
            _voice = gameObject.AddComponent<VoiceCoach>();
            NextSegment();
        }

        void BuildProgram()
        {
            float Wave(float t, float period) => 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI / period);
            _program.Add(new Segment { Pose = "squat", Label = "Good squats", Seconds = 10f,
                Drive = (s, t) => { s.SquatDepth = 0.95f * Wave(t, 2.6f); s.SquatTorsoLeanDeg = 8f; s.SquatKneeCaveDeg = 0f; } });
            _program.Add(new Segment { Pose = "squat", Label = "Mistake: too shallow", Seconds = 9f,
                Drive = (s, t) => { s.SquatDepth = 0.55f * Wave(t, 2.6f); s.SquatTorsoLeanDeg = 8f; s.SquatKneeCaveDeg = 0f; } });
            _program.Add(new Segment { Pose = "squat", Label = "Mistake: chest falling forward", Seconds = 9f,
                Drive = (s, t) => { s.SquatDepth = 0.95f * Wave(t, 2.6f); s.SquatTorsoLeanDeg = 40f; s.SquatKneeCaveDeg = 0f; } });
            _program.Add(new Segment { Pose = "warrior2", Label = "Good Warrior II", Seconds = 6f,
                Drive = (s, t) => { s.WarriorKneeDeg = 95f; s.ActiveSide = PoseSide.Right; } });
            _program.Add(new Segment { Pose = "warrior2", Label = "Mistake: front knee too straight", Seconds = 6f,
                Drive = (s, t) => { s.WarriorKneeDeg = 150f; s.ActiveSide = PoseSide.Right; } });
            _program.Add(new Segment { Pose = "tree", Label = "Good Tree Pose", Seconds = 6f,
                Drive = (s, t) => { s.TreeTurnoutDeg = 75f; s.ActiveSide = PoseSide.Left; } });
            _program.Add(new Segment { Pose = "tree", Label = "Mistake: knee not open", Seconds = 6f,
                Drive = (s, t) => { s.TreeTurnoutDeg = 25f; s.ActiveSide = PoseSide.Left; } });
        }

        void NextSegment()
        {
            _segment = (_segment + 1) % _program.Count;
            _segmentStart = Time.time;
            var seg = _program[_segment];
            _sim.Pose = seg.Pose;
            _engine = new Engine();
            _voice?.OnPoseChanged();
            Debug.Log($"[FormCoach] segment {_segment}: {seg.Pose} - {seg.Label}");
        }

        void Update()
        {
            if (_rules == null) return;
            var seg = _program[_segment];
            float t = Time.time - _segmentStart;
            if (t >= seg.Seconds) { NextSegment(); seg = _program[_segment]; t = 0f; }

            var rule = _rules.Get(seg.Pose);
            if (rule == null) return;

            seg.Drive(_sim, t);
            var frame = SimulatorPoseInputSource.BuildFrame(_sim, Time.time);
            var eval = _engine.Evaluate(frame, rule);
            _figure.Show(frame, eval.JointStatuses);
            _sideFigure.Show(frame, eval.JointStatuses);

            var tip = eval.ActiveTip;
            RuleCheck tipCheck = null;
            if (tip != null)
                foreach (var c in rule.Checks)
                    if (c.Id == tip.CheckId) { tipCheck = c; break; }
            if (tipCheck != null) { _arc.Show(tip, tipCheck); _sideArc.Show(tip, tipCheck); }
            else { _arc.Hide(); _sideArc.Hide(); }
            _voice?.Process(eval);

            string tipText = tip != null ? tip.Tip : "Good form - keep it up!";
            Color tipColor = tip == null ? PoseFigure.Green : PoseFigure.ColorFor(tip.Status);
            string stats = rule.Type == "dynamic"
                ? $"Score {eval.Score}   Reps {eval.RepCount}   {eval.SquatPhase}"
                : $"Score {eval.Score}   Side {eval.DetectedSide}";
            _panel.Set($"{rule.Title}  -  {seg.Label}", "SIMULATED INPUT", tipText, tipColor, stats);

            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + 1f;
                Debug.Log($"[FormCoach] pose={seg.Pose} score={eval.Score} reps={eval.RepCount} phase={eval.SquatPhase} side={eval.DetectedSide} tip={(tip != null ? tip.CheckId + ":" + tip.Status : "none")}");
            }
        }
    }
}
