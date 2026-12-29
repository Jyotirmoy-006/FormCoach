using System.Collections.Generic;
using FormCoach.PoseEngine;
using UnityEngine;
using Engine = FormCoach.PoseEngine.PoseEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Auto-playing demo: the Simulator input runs a scripted programme (good form, then common
    /// mistakes) through the real pose engine, and the result is shown on a Spatial Mirror figure
    /// with a Personal Ghost overlay, angle arcs, 3D arrows, and Worst-Moment 3D replay.
    /// Needs no input at all, so it doubles as the judge-safe default/fallback mode, while the
    /// hand-pointer SpatialMenu lets users pick Pose, Mode, Ghost, and Worst Replay directly.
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
        ClipLibrary _clips;
        PoseFigure _figure;
        PoseFigure _sideFigure;
        PoseFigure _ghostFigure;
        PoseFigure _sideGhostFigure;
        ArcOverlay _arc, _sideArc;
        ArrowOverlay _arrow, _sideArrow;
        InfoPanel _panel;
        VoiceCoach _voice;
        SpatialMenu _menu;
        HandPointer _pointer;
        Engine _engine;

        readonly List<Segment> _program = new List<Segment>();
        readonly SimulatorSettings _sim = new SimulatorSettings();
        int _segment = -1;
        float _segmentStart;
        float _nextLog;

        AppMode _mode = AppMode.AutoDemo;
        string _selectedPose = "squat";
        int _simFormMode; // 0 = Auto (Good/Mistake), 1 = Good, 2 = Mistake
        float _simStart;

        int _clipIndex;
        RecordedClipDto _activeClip;
        RecordedClipPoseInputSource _clipSource;
        PoseFrame _clipFrame;
        float _clipTimer;
        bool _showGhost = true;

        bool _replayMode;
        WorstMomentSnapshot _sessionWorst;
        string _sessionWorstPose;

        SensorBridgeClient _bridge;
        bool _wasLiveReceiving;
        bool _wasBridgeFallback;
        float _lastLiveFrameTs = -1f;
        BridgeSnapshot _bridgeState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("FormCoachDemo").AddComponent<FormCoachDemo>();

        void Start()
        {
            _rules = RuleLibrary.Load();
            _clips = ClipLibrary.Load();
            BuildProgram();

            var stage = new GameObject("Stage").transform;
            stage.position = new Vector3(0f, 0f, 2.2f);

            _figure = new GameObject("MirrorFigure").AddComponent<PoseFigure>();
            _figure.transform.SetParent(stage, false);
            _figure.mirror = true;

            _ghostFigure = new GameObject("MirrorGhost").AddComponent<PoseFigure>();
            _ghostFigure.transform.SetParent(stage, false);
            _ghostFigure.mirror = true;
            _ghostFigure.isGhost = true;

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

            _sideGhostFigure = new GameObject("SideGhost").AddComponent<PoseFigure>();
            _sideGhostFigure.transform.SetParent(side, false);
            _sideGhostFigure.mirror = true;
            _sideGhostFigure.isGhost = true;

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
            _arrow = ArrowOverlay.Attach(_figure);
            _sideArrow = ArrowOverlay.Attach(_sideFigure);

            _panel = InfoPanel.Create(stage, new Vector3(0f, 2.15f, 0f));
            _voice = gameObject.AddComponent<VoiceCoach>();
            _menu = SpatialMenu.Create(stage, new Vector3(-1.02f, 1.36f, -0.20f), Quaternion.Euler(0f, -22f, 0f));
            _menu.OnModeSelected += SetMode;
            _menu.OnPoseSelected += SelectPose;
            _menu.OnSimFormCycle += CycleAuxAction;
            _menu.OnGhostToggle += ToggleGhost;
            _menu.OnReplayToggle += ToggleReplay;
            _pointer = gameObject.AddComponent<HandPointer>();

            NextSegment();
        }

        static float Wave(float t, float period) => 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI / period);

        void BuildProgram()
        {
            _program.Add(new Segment { Pose = "squat", Label = "Good squats", Seconds = 10f,
                Drive = (s, t) => { s.SquatDepth = 0.95f * Wave(t, 2.6f); s.SquatTorsoLeanDeg = 8f; s.SquatKneeCaveDeg = 0f; } });
            _program.Add(new Segment { Pose = "squat", Label = "Mistake: too shallow", Seconds = 9f,
                Drive = (s, t) => { s.SquatDepth = 0.62f * Wave(t, 2.6f); s.SquatTorsoLeanDeg = 8f; s.SquatKneeCaveDeg = 0f; } });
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

        void ClearReplay(bool resetWorst)
        {
            _replayMode = false;
            if (_figure != null) _figure.transform.localRotation = Quaternion.identity;
            if (_ghostFigure != null) _ghostFigure.transform.localRotation = Quaternion.identity;
            if (resetWorst)
            {
                _sessionWorst = null;
                _sessionWorstPose = null;
            }
        }

        void OnDestroy() => _bridge?.Stop();

        void EnsureBridgeStarted()
        {
            if (_bridge == null)
                _bridge = new SensorBridgeClient(SensorBridgeClient.ResolveHost(Application.persistentDataPath), SensorBridgeClient.DefaultPort, msg => Debug.Log(msg));
            _bridge.Start();
        }

        void StopBridge()
        {
            _bridge?.Stop();
            _wasLiveReceiving = false;
            _wasBridgeFallback = false;
            _lastLiveFrameTs = -1f;
            _bridgeState = default;
        }

        void SetMode(AppMode mode)
        {
            ClearReplay(true);
            _mode = mode;
            _simStart = Time.time;
            _engine = new Engine();
            _voice?.OnPoseChanged();
            if (mode == AppMode.LiveBridge)
            {
                _clipIndex = 0;
                LoadClipForSelectedPose();
                _wasLiveReceiving = false;
                _wasBridgeFallback = false;
                _lastLiveFrameTs = -1f;
                EnsureBridgeStarted();
                Debug.Log($"[FormCoach] mode=LiveBridge pose={_selectedPose} endpoint={_bridge.Endpoint}");
            }
            else
            {
                StopBridge();
                if (mode == AppMode.AutoDemo)
                {
                    _activeClip = null;
                    _clipSource = null;
                    _segment = -1;
                    NextSegment();
                }
                else if (mode == AppMode.RecordedClip)
                {
                    _clipIndex = 0;
                    LoadClipForSelectedPose();
                }
                else
                {
                    _activeClip = null;
                    _clipSource = null;
                    _sim.Pose = _selectedPose;
                    Debug.Log($"[FormCoach] mode=Simulator pose={_selectedPose} form={SimFormName()}");
                }
            }
            RefreshMenu();
        }

        void SelectPose(string pose)
        {
            ClearReplay(true);
            _selectedPose = pose;
            _simStart = Time.time;
            _engine = new Engine();
            _voice?.OnPoseChanged();
            if (_mode == AppMode.AutoDemo) _mode = AppMode.Simulator;

            if (_mode == AppMode.RecordedClip || _mode == AppMode.LiveBridge)
            {
                _clipIndex = 0;
                LoadClipForSelectedPose();
                _lastLiveFrameTs = -1f;
                Debug.Log($"[FormCoach] select pose={_selectedPose} mode={_mode}");
            }
            else
            {
                _sim.Pose = _selectedPose;
                Debug.Log($"[FormCoach] select pose={_selectedPose} mode={_mode}");
            }
            RefreshMenu();
        }

        void LoadClipForSelectedPose()
        {
            _activeClip = _clips != null ? _clips.Get(_selectedPose, _clipIndex) : null;
            if (_activeClip == null)
            {
                _clipSource = null;
                _clipFrame = null;
                _segment = -1;
                NextSegment();
                Debug.Log($"[FormCoach] mode=RecordedClip pose={_selectedPose} fallback=AutoDemo");
                return;
            }
            _clipSource = new RecordedClipPoseInputSource(_activeClip);
            _clipFrame = null;
            _clipTimer = 0f;
            StepClipFrame();
            Debug.Log($"[FormCoach] mode=RecordedClip pose={_activeClip.Pose} label={_activeClip.Label} frames={_activeClip.Frames.Length} fps={_activeClip.Fps}");
        }

        void StepClipFrame()
        {
            if (_clipSource == null) return;
            if (_clipSource.TryReadFrame(out var next) && next != null)
                _clipFrame = next;
        }

        void CycleAuxAction()
        {
            ClearReplay(false);
            if (_mode == AppMode.RecordedClip || _mode == AppMode.LiveBridge)
            {
                int count = _clips != null ? _clips.CountForPose(_selectedPose) : 0;
                if (count > 1)
                {
                    _clipIndex = (_clipIndex + 1) % count;
                    if (_mode == AppMode.RecordedClip)
                    {
                        _engine = new Engine();
                        _voice?.OnPoseChanged();
                    }
                    LoadClipForSelectedPose();
                    RefreshMenu();
                }
                return;
            }

            _simFormMode = (_simFormMode + 1) % 3;
            if (_mode == AppMode.AutoDemo)
            {
                _mode = AppMode.Simulator;
                _simStart = Time.time;
                _engine = new Engine();
                _voice?.OnPoseChanged();
                _sim.Pose = _selectedPose;
            }
            Debug.Log($"[FormCoach] simForm={SimFormName()}");
            RefreshMenu();
        }

        void ToggleGhost()
        {
            _showGhost = !_showGhost;
            Debug.Log($"[FormCoach] ghost={(_showGhost ? "on" : "off")}");
            RefreshMenu();
        }

        void ToggleReplay()
        {
            if (_replayMode)
            {
                ClearReplay(false);
                Debug.Log("[FormCoach] replay=off");
                RefreshMenu();
                return;
            }
            if (_sessionWorst == null)
            {
                Debug.Log("[FormCoach] replay=unavailable");
                RefreshMenu();
                return;
            }
            _replayMode = true;
            Debug.Log($"[FormCoach] replay=on pose={_sessionWorstPose} score={_sessionWorst.Score} tip={_sessionWorst.ActiveTip?.CheckId}");
            RefreshMenu();
        }

        string SimFormName() => _simFormMode == 1 ? "Good" : _simFormMode == 2 ? "Mistake" : "Auto";

        void RefreshMenu()
        {
            if (_menu == null) return;
            bool clipFallback = _mode == AppMode.RecordedClip && _activeClip == null;
            string shownPose = _replayMode && !string.IsNullOrEmpty(_sessionWorstPose)
                ? _sessionWorstPose
                : ((_mode == AppMode.AutoDemo || clipFallback) && _segment >= 0
                    ? _program[_segment].Pose
                    : _selectedPose);

            string auxLabel;
            string status;
            if (_replayMode && _sessionWorst != null)
            {
                auxLabel = $"Sim Form: {SimFormName()}";
                status = $"3D Replay: score {_sessionWorst.Score}";
            }
            else if (_mode == AppMode.LiveBridge)
            {
                auxLabel = _bridgeState.Receiving
                    ? $"Bridge: {_bridge?.Endpoint}"
                    : (_activeClip != null ? $"Fallback: {_activeClip.Label.Replace('_', ' ')}" : "Fallback: Auto Demo");
                status = _bridgeState.Receiving
                    ? (_bridgeState.BodyPresent ? $"Live Bridge: {_selectedPose}" : "Live Bridge: waiting for body")
                    : $"Bridge offline -> Fallback";
            }
            else if (_mode == AppMode.RecordedClip)
            {
                if (_activeClip != null)
                {
                    int n = _clips.CountForPose(_selectedPose);
                    auxLabel = $"Clip: {_activeClip.Label.Replace('_', ' ')} ({_clipIndex + 1}/{n})";
                    status = $"Recorded Clip: {_activeClip.Pose}";
                }
                else
                {
                    auxLabel = "No clip -> Demo fallback";
                    status = $"No clip for {_selectedPose}";
                }
            }
            else if (_mode == AppMode.AutoDemo)
            {
                auxLabel = $"Sim Form: {SimFormName()}";
                status = "Auto Demo (default)";
            }
            else
            {
                auxLabel = $"Sim Form: {SimFormName()}";
                status = $"Simulator: {_selectedPose}";
            }

            _menu.SetState(_mode, shownPose, auxLabel, _showGhost, _replayMode, _sessionWorst != null, status);
        }

        void NextSegment()
        {
            _segment = (_segment + 1) % _program.Count;
            _segmentStart = Time.time;
            var seg = _program[_segment];
            _sim.Pose = seg.Pose;
            _engine = new Engine();
            _voice?.OnPoseChanged();
            RefreshMenu();
            Debug.Log($"[FormCoach] segment {_segment}: {seg.Pose} - {seg.Label}");
        }

        string DriveManualSimulator(string pose, float t)
        {
            bool mistake = _simFormMode == 2 || (_simFormMode == 0 && (Mathf.FloorToInt(t / 5f) % 2 == 1));
            _sim.Pose = pose;
            _sim.SquatKneeCaveDeg = 0f;
            if (pose == "warrior2")
            {
                _sim.ActiveSide = PoseSide.Right;
                _sim.WarriorKneeDeg = mistake ? 150f : 95f;
                return mistake ? "Mistake: front knee too straight" : "Good Warrior II";
            }
            if (pose == "tree")
            {
                _sim.ActiveSide = PoseSide.Left;
                _sim.TreeTurnoutDeg = mistake ? 25f : 75f;
                return mistake ? "Mistake: knee not open" : "Good Tree Pose";
            }
            _sim.SquatDepth = (mistake ? 0.62f : 0.95f) * Wave(t, 2.6f);
            _sim.SquatTorsoLeanDeg = 8f;
            return mistake ? "Mistake: too shallow" : "Good squats";
        }

        void Update()
        {
            if (_rules == null) return;

            if (_replayMode && _sessionWorst != null)
            {
                RenderReplay(_sessionWorst, _sessionWorstPose);
                return;
            }

            string activePose;
            string segLabel;
            string badge;
            PoseFrame frame;

            bool useFallbackClip = false;
            bool simFallback = false;
            if (_mode == AppMode.LiveBridge)
            {
                _bridgeState = _bridge != null ? _bridge.Poll() : default;
                if (_bridgeState.Receiving)
                {
                    if (!_wasLiveReceiving)
                    {
                        _wasLiveReceiving = true;
                        _wasBridgeFallback = false;
                        _engine = new Engine();
                        _voice?.OnPoseChanged();
                        _lastLiveFrameTs = -1f;
                        RefreshMenu();
                    }

                    if (_bridgeState.BodyPresent && _bridgeState.Frame != null)
                    {
                        if (_lastLiveFrameTs >= 0f && _bridgeState.Frame.TimestampSeconds < _lastLiveFrameTs - 0.1f)
                        {
                            _engine = new Engine();
                            _voice?.OnPoseChanged();
                        }
                        _lastLiveFrameTs = _bridgeState.Frame.TimestampSeconds;
                    }
                    else
                    {
                        var liveRule = _rules.Get(_selectedPose);
                        var standing = SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), Time.time);
                        var waitStatuses = new JointStatus[PoseFrame.CoreJointCount];
                        for (int i = 0; i < waitStatuses.Length; i++) waitStatuses[i] = JointStatus.LowConfidence;
                        _figure.Show(standing, waitStatuses);
                        _sideFigure.Show(standing, waitStatuses);
                        ShowGhost(null);
                        _arc.Hide();
                        _sideArc.Hide();
                        _arrow.Hide();
                        _sideArrow.Hide();
                        if (liveRule != null)
                            _panel.Set($"{liveRule.Title}  -  No body detected", "LIVE BRIDGE (NO BODY)", "Step back so your full body is visible.", PoseFigure.Yellow, $"Waiting on {_bridge?.Endpoint}");
                        if (Time.time >= _nextLog)
                        {
                            _nextLog = Time.time + 1f;
                            Debug.Log($"[FormCoach] mode=LiveBridge pose={_selectedPose} status=no_body pkts={_bridgeState.PacketCount}");
                        }
                        return;
                    }
                }
                else
                {
                    if (_wasLiveReceiving || !_wasBridgeFallback)
                    {
                        _wasLiveReceiving = false;
                        _wasBridgeFallback = true;
                        _engine = new Engine();
                        _voice?.OnPoseChanged();
                        RefreshMenu();
                    }
                    useFallbackClip = _activeClip != null && _clipSource != null;
                    simFallback = !useFallbackClip;
                }
            }

            if (_mode == AppMode.LiveBridge && _bridgeState.Receiving && _bridgeState.BodyPresent && _bridgeState.Frame != null)
            {
                activePose = _selectedPose;
                segLabel = "Live webcam stream";
                badge = "LIVE BRIDGE";
                frame = _bridgeState.Frame;
            }
            else if ((_mode == AppMode.RecordedClip || useFallbackClip) && _activeClip != null && _clipSource != null)
            {
                activePose = _activeClip.Pose;
                segLabel = _activeClip.Label.Replace('_', ' ');
                badge = useFallbackClip ? "BRIDGE FALLBACK (CLIP)" : "RECORDED CLIP";
                float step = 1f / Mathf.Max(1f, _activeClip.Fps);
                _clipTimer += Time.deltaTime;
                while (_clipTimer >= step)
                {
                    _clipTimer -= step;
                    StepClipFrame();
                }
                if (_clipFrame == null) return;
                frame = _clipFrame;
            }
            else if (_mode == AppMode.Simulator)
            {
                activePose = _selectedPose;
                segLabel = DriveManualSimulator(activePose, Time.time - _simStart);
                badge = "SIMULATED INPUT";
                frame = SimulatorPoseInputSource.BuildFrame(_sim, Time.time);
            }
            else
            {
                var seg = _program[_segment];
                float t = Time.time - _segmentStart;
                if (t >= seg.Seconds) { NextSegment(); seg = _program[_segment]; t = 0f; }
                activePose = seg.Pose;
                segLabel = seg.Label;
                seg.Drive(_sim, t);
                badge = simFallback
                    ? "BRIDGE FALLBACK (DEMO)"
                    : (_mode == AppMode.RecordedClip ? "NO CLIP - DEMO FALLBACK" : "SIMULATED INPUT");
                frame = SimulatorPoseInputSource.BuildFrame(_sim, Time.time);
            }

            var rule = _rules.Get(activePose);
            if (rule == null) return;

            var eval = _engine.Evaluate(frame, rule);
            if (eval.WorstMoment != null && (_sessionWorst == null || eval.WorstMoment.Score < _sessionWorst.Score))
            {
                bool firstWorst = _sessionWorst == null;
                _sessionWorst = eval.WorstMoment;
                _sessionWorstPose = activePose;
                if (firstWorst) RefreshMenu();
            }

            _figure.Show(frame, eval.JointStatuses);
            _sideFigure.Show(frame, eval.JointStatuses);

            ShowGhost(eval.GhostPose);
            ShowTipVisuals(rule, eval.ActiveTip);
            _voice?.Process(eval);

            var tip = eval.ActiveTip;
            string tipText = tip != null ? tip.Tip : "Good form - keep it up!";
            Color tipColor = tip == null ? PoseFigure.Green : PoseFigure.ColorFor(tip.Status);
            string stats = rule.Type == "dynamic"
                ? $"Score {eval.Score}   Reps {eval.RepCount}   {eval.SquatPhase}"
                : $"Score {eval.Score}   Side {eval.DetectedSide}";
            _panel.Set($"{rule.Title}  -  {segLabel}", badge, tipText, tipColor, stats);

            if (Time.time >= _nextLog)
            {
                _nextLog = Time.time + 1f;
                Debug.Log($"[FormCoach] mode={_mode} pose={activePose} score={eval.Score} reps={eval.RepCount} phase={eval.SquatPhase} side={eval.DetectedSide} tip={(tip != null ? tip.CheckId + ":" + tip.Status : "none")}");
            }
        }

        void RenderReplay(WorstMomentSnapshot snap, string pose)
        {
            var rule = _rules.Get(pose);
            if (rule == null || snap.Frame == null) return;

            // Turntable rotation lets judges inspect the frozen 3D mistake from every angle.
            float angle = Time.deltaTime * 22f;
            _figure.transform.Rotate(Vector3.up, angle, Space.Self);
            _ghostFigure.transform.rotation = _figure.transform.rotation;

            var statuses = new JointStatus[PoseFrame.CoreJointCount];
            for (int i = 0; i < statuses.Length; i++) statuses[i] = JointStatus.Green;
            if (snap.Evaluations != null)
            {
                foreach (var e in snap.Evaluations)
                {
                    int idx = (int)e.AnchorJoint;
                    if (e.Status == JointStatus.LowConfidence) statuses[idx] = JointStatus.LowConfidence;
                    else if (e.Status == JointStatus.Red || (e.Status == JointStatus.Yellow && statuses[idx] != JointStatus.Red))
                        statuses[idx] = e.Status;
                }
            }

            _figure.Show(snap.Frame, statuses);
            _sideFigure.Show(snap.Frame, statuses);
            ShowGhost(snap.GhostPose);
            ShowTipVisuals(rule, snap.ActiveTip);

            var tip = snap.ActiveTip;
            string tipText = tip != null ? tip.Tip : "Worst captured moment";
            Color tipColor = tip == null ? PoseFigure.Yellow : PoseFigure.ColorFor(tip.Status);
            string repPart = snap.RepNumber.HasValue ? $"   Rep {snap.RepNumber.Value}" : string.Empty;
            _panel.Set($"{rule.Title}  -  WORST MOMENT REPLAY", "3D REPLAY", tipText, tipColor, $"Worst Score {snap.Score}{repPart}   Side {snap.Side}");
        }

        void ShowGhost(System.Numerics.Vector3[] ghostPose)
        {
            bool visible = _showGhost && ghostPose != null && ghostPose.Length == PoseFrame.CoreJointCount;
            _ghostFigure.gameObject.SetActive(visible);
            _sideGhostFigure.gameObject.SetActive(visible);
            if (visible)
            {
                _ghostFigure.ShowPositions(ghostPose, _figure.LastLiftY);
                _sideGhostFigure.ShowPositions(ghostPose, _sideFigure.LastLiftY);
            }
        }

        void ShowTipVisuals(PoseRuleSet rule, JointEvaluation tip)
        {
            RuleCheck tipCheck = null;
            if (tip != null)
                foreach (var c in rule.Checks)
                    if (c.Id == tip.CheckId) { tipCheck = c; break; }
            if (tipCheck != null)
            {
                _arc.Show(tip, tipCheck);
                _sideArc.Show(tip, tipCheck);
                _arrow.Show(tip);
                _sideArrow.Show(tip);
            }
            else
            {
                _arc.Hide();
                _sideArc.Hide();
                _arrow.Hide();
                _sideArrow.Hide();
            }
        }
    }
}
