#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FormCoach.PoseEngine
{
    public sealed class PoseEngine
    {
        private sealed class DebounceEntry
        {
            public JointStatus Candidate;
            public float Since;
            public JointStatus Committed;
        }

        private readonly float _smoothingAlpha;
        private readonly Dictionary<string, DebounceEntry> _debounce = new();

        private PoseFrame? _smoothed;
        private SquatPhase _squatPhase = SquatPhase.Standing;
        private int _repCount;
        private float _minKneeInRep = 180f;
        private int _sessionWorstScore = 101;
        private WorstMomentSnapshot? _worstSnapshot;
        private readonly Dictionary<string, JointStatus> _previousCheckStatus = new();
        private float _lastVisibilityEventTime = -10f;

        public CalibratedBones Bones { get; private set; } = new();

        public PoseEngine(float smoothingAlpha = 0.36f)
        {
            _smoothingAlpha = Math.Clamp(smoothingAlpha, 0.05f, 1f);
        }

        public void SetCalibratedBones(CalibratedBones bones)
        {
            Bones = PoseMath.ClampProportions(bones);
        }

        public void Reset()
        {
            _smoothed = null;
            _debounce.Clear();
            _previousCheckStatus.Clear();
            _lastVisibilityEventTime = -10f;
            _squatPhase = SquatPhase.Standing;
            _repCount = 0;
            _minKneeInRep = 180f;
            _sessionWorstScore = 101;
            _worstSnapshot = null;
        }

        public PoseSide DetectActiveSide(PoseFrame frame, string pose)
        {
            if (pose == "squat") return PoseSide.None;

            if (pose == "warrior2")
            {
                float leftAngle = PoseMath.JointAngleDeg(
                    frame[CoreJoint.LeftHip].Position,
                    frame[CoreJoint.LeftKnee].Position,
                    frame[CoreJoint.LeftAnkle].Position);
                float rightAngle = PoseMath.JointAngleDeg(
                    frame[CoreJoint.RightHip].Position,
                    frame[CoreJoint.RightKnee].Position,
                    frame[CoreJoint.RightAnkle].Position);
                return leftAngle < rightAngle ? PoseSide.Left : PoseSide.Right;
            }

            // Tree Pose: raised ankle is higher in Y
            return frame[CoreJoint.LeftAnkle].Position.Y > frame[CoreJoint.RightAnkle].Position.Y
                ? PoseSide.Left
                : PoseSide.Right;
        }

        public PoseEvaluation Evaluate(PoseFrame rawFrame, PoseRuleSet rule, bool disableSmoothing = false)
        {
            var frame = disableSmoothing ? rawFrame : Smooth(rawFrame);
            var side = rule.AutoDetectSide ? DetectActiveSide(frame, rule.Pose) : PoseSide.None;
            float t = frame.TimestampSeconds;

            var jointStatuses = new JointStatus[PoseFrame.CoreJointCount];
            int lowConfCount = 0;

            for (int i = 0; i < PoseFrame.CoreJointCount; i++)
            {
                if (frame.Joints[i].Confidence < rule.ConfidenceThreshold)
                {
                    jointStatuses[i] = JointStatus.LowConfidence;
                    lowConfCount++;
                }
                else
                {
                    jointStatuses[i] = JointStatus.Green;
                }
            }

            // Squat rep state machine: Standing -> GoingDown -> Bottom -> ComingUp.
            // Runs before check evaluation so squat depth is judged against the current phase.
            float meanKnee = 0.5f * (
                PoseMath.JointAngleDeg(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.LeftKnee].Position, frame[CoreJoint.LeftAnkle].Position) +
                PoseMath.JointAngleDeg(frame[CoreJoint.RightHip].Position, frame[CoreJoint.RightKnee].Position, frame[CoreJoint.RightAnkle].Position));

            bool repCompleted = false;
            if (rule.Pose == "squat")
            {
                switch (_squatPhase)
                {
                    case SquatPhase.Standing:
                        if (meanKnee < 155f)
                        {
                            _squatPhase = SquatPhase.GoingDown;
                            _minKneeInRep = meanKnee;
                        }
                        break;
                    case SquatPhase.GoingDown:
                        _minKneeInRep = MathF.Min(_minKneeInRep, meanKnee);
                        if (meanKnee <= 130f) _squatPhase = SquatPhase.Bottom;
                        else if (meanKnee > 162f) _squatPhase = SquatPhase.Standing;
                        break;
                    case SquatPhase.Bottom:
                        _minKneeInRep = MathF.Min(_minKneeInRep, meanKnee);
                        if (meanKnee > _minKneeInRep + 16f) _squatPhase = SquatPhase.ComingUp;
                        break;
                    case SquatPhase.ComingUp:
                        if (meanKnee >= 158f)
                        {
                            _squatPhase = SquatPhase.Standing;
                            _repCount++;
                            repCompleted = true;
                        }
                        else if (meanKnee < _minKneeInRep + 5f)
                        {
                            _squatPhase = SquatPhase.Bottom;
                        }
                        break;
                }
            }

            var evals = new List<JointEvaluation>(rule.Checks.Length);

            foreach (var check in rule.Checks)
            {
                var resolvedJoints = check.Joints
                    .Select(name => ResolveJoint(Enum.Parse<CoreJoint>(name), check.SideBound, side))
                    .ToArray();
                var anchor = ResolveJoint(Enum.Parse<CoreJoint>(check.AnchorJoint), check.SideBound, side);

                bool occluded = resolvedJoints.Any(j => frame[j].Confidence < rule.ConfidenceThreshold);
                if (occluded)
                {
                    var status = ApplyDebounce(check.Id, JointStatus.LowConfidence, t, 0.05f);
                    jointStatuses[(int)anchor] = JointStatus.LowConfidence;
                    evals.Add(new JointEvaluation
                    {
                        CheckId = check.Id,
                        Label = check.Label,
                        AnchorJoint = anchor,
                        Joints = resolvedJoints,
                        MeasuredDeg = 0f,
                        TargetMin = check.TargetMin,
                        TargetMax = check.TargetMax,
                        Margin = check.Margin,
                        RawStatus = JointStatus.LowConfidence,
                        Status = status,
                        Priority = check.Priority,
                        DeviationDeg = 0f,
                        Side = side
                    });
                    continue;
                }

                float measured = MeasureMetric(check, frame, resolvedJoints, side);
                var (rawStatus, deviation, isLow) = ComputeStatus(measured, check.TargetMin, check.TargetMax, check.Margin);
                // Squat depth is only judged at the bottom of the rep; keep it neutral elsewhere
                // so it doesn't flash red while descending or rising.
                bool depthOffBottom = rule.Pose == "squat"
                    && check.Id == "squat_knee_depth"
                    && _squatPhase != SquatPhase.Bottom;
                if (depthOffBottom) rawStatus = JointStatus.Green;
                var debounced = ApplyDebounce(check.Id, rawStatus, t, rule.HoldDebounceSeconds);
                if (depthOffBottom) debounced = JointStatus.Green;

                var existingColor = jointStatuses[(int)anchor];
                if (debounced == JointStatus.Red || (debounced == JointStatus.Yellow && existingColor != JointStatus.Red))
                    jointStatuses[(int)anchor] = debounced;

                Vector3? arrow = null;
                if (debounced != JointStatus.Green)
                {
                    var arr = isLow ? check.ArrowDirectionLow : check.ArrowDirectionHigh;
                    float ax = arr.Length > 0 ? arr[0] : 0f;
                    float ay = arr.Length > 1 ? arr[1] : 0f;
                    float az = arr.Length > 2 ? arr[2] : 0f;
                    if (check.SideBound == "active" && side == PoseSide.Left) ax = -ax;
                    arrow = new Vector3(ax, ay, az);
                }

                evals.Add(new JointEvaluation
                {
                    CheckId = check.Id,
                    Label = check.Label,
                    AnchorJoint = anchor,
                    Joints = resolvedJoints,
                    MeasuredDeg = measured,
                    TargetMin = check.TargetMin,
                    TargetMax = check.TargetMax,
                    Margin = check.Margin,
                    RawStatus = rawStatus,
                    Status = debounced,
                    Priority = check.Priority,
                    DeviationDeg = deviation,
                    Tip = debounced == JointStatus.Green ? null : (isLow ? check.TipLow : check.TipHigh),
                    ArrowDirection = arrow,
                    Side = side
                });
            }

            var judged = evals.Where(e => e.Status != JointStatus.LowConfidence).ToList();
            int score = 100;
            if (judged.Count > 0)
            {
                float total = 0f;
                foreach (var e in judged)
                {
                    total += e.Status switch
                    {
                        JointStatus.Green => 100f,
                        JointStatus.Yellow => MathF.Max(55f, 85f - e.DeviationDeg * 1.1f),
                        _ => MathF.Max(15f, 55f - e.DeviationDeg * 1.4f)
                    };
                }
                score = (int)MathF.Round(total / judged.Count);
            }

            // One tip at a time: rank Red above Yellow, then lowest priority number
            var activeTip = (rule.Pose == "squat" && _squatPhase == SquatPhase.Standing)
                ? null
                : evals
                    .Where(e => e.Status is JointStatus.Red or JointStatus.Yellow)
                    .OrderBy(e => e.Status == JointStatus.Red ? 0 : 1)
                    .ThenBy(e => e.Priority)
                    .FirstOrDefault();

            var events = new List<PoseEvent>();
            if (repCompleted)
            {
                events.Add(new PoseEvent
                {
                    Kind = PoseEventKind.RepCompleted,
                    Message = $"Rep {_repCount} complete",
                    TimestampSeconds = t
                });
            }

            foreach (var e in evals)
            {
                if (_previousCheckStatus.TryGetValue(e.CheckId, out var prev))
                {
                    if ((prev == JointStatus.Red || prev == JointStatus.Yellow) && e.Status == JointStatus.Green)
                    {
                        events.Add(new PoseEvent
                        {
                            Kind = PoseEventKind.CheckFixed,
                            Message = $"{e.Label} fixed",
                            CheckId = e.CheckId,
                            Joint = e.AnchorJoint,
                            TimestampSeconds = t
                        });
                    }
                }
                _previousCheckStatus[e.CheckId] = e.Status;
            }

            if (lowConfCount > 0 && t - _lastVisibilityEventTime >= 4.0f)
            {
                _lastVisibilityEventTime = t;
                var firstHidden = evals.FirstOrDefault(e => e.Status == JointStatus.LowConfidence);
                string visMsg = rule.CameraView == "side"
                    ? "Turn sideways so I can see your knees and hips."
                    : "Step back so your full body is visible.";
                events.Add(new PoseEvent
                {
                    Kind = PoseEventKind.NeedVisibility,
                    Message = visMsg,
                    CheckId = firstHidden?.CheckId,
                    Joint = firstHidden?.AnchorJoint,
                    TimestampSeconds = t
                });
            }

            float ghostDepth = rule.Pose == "squat" && _squatPhase == SquatPhase.Standing ? 0.0f : 0.94f;
            var ghostPose = PoseMath.BuildPersonalGhost(frame, rule.Pose, side, Bones, ghostDepth);

            bool inEvalWindow = rule.Pose != "squat" || _squatPhase == SquatPhase.Bottom;
            if (inEvalWindow && activeTip is not null && score <= _sessionWorstScore)
            {
                _sessionWorstScore = score;
                _worstSnapshot = new WorstMomentSnapshot
                {
                    Frame = frame.Clone(),
                    Score = score,
                    TimestampSeconds = t,
                    Side = side,
                    Evaluations = evals.ToArray(),
                    ActiveTip = activeTip,
                    RepNumber = rule.Pose == "squat" ? _repCount + 1 : null,
                    GhostPose = ghostPose
                };
            }

            if (repCompleted)
            {
                _minKneeInRep = 180f;
            }

            return new PoseEvaluation
            {
                Pose = rule.Pose,
                TimestampSeconds = t,
                DetectedSide = side,
                SquatPhase = _squatPhase,
                RepCount = _repCount,
                Score = score,
                JointStatuses = jointStatuses,
                Evaluations = evals,
                ActiveTip = activeTip,
                WorstMoment = _worstSnapshot,
                LowConfidenceCount = lowConfCount,
                GhostPose = ghostPose,
                Events = events
            };
        }

        private PoseFrame Smooth(PoseFrame frame)
        {
            if (_smoothed is null || frame.TimestampSeconds < _smoothed.TimestampSeconds)
            {
                // Clip looped back to the start; re-arm the visibility timer.
                _lastVisibilityEventTime = -10f;
                _smoothed = frame.Clone();
                return _smoothed;
            }

            var next = new JointSample[PoseFrame.CoreJointCount];
            for (int i = 0; i < PoseFrame.CoreJointCount; i++)
            {
                var prev = _smoothed.Joints[i];
                var curr = frame.Joints[i];
                next[i] = new JointSample(Vector3.Lerp(prev.Position, curr.Position, _smoothingAlpha), curr.Confidence);
            }

            _smoothed = new PoseFrame(frame.TimestampSeconds, frame.IsValid, next);
            return _smoothed;
        }

        private JointStatus ApplyDebounce(string checkId, JointStatus raw, float t, float holdSeconds)
        {
            if (!_debounce.TryGetValue(checkId, out var entry))
            {
                _debounce[checkId] = new DebounceEntry { Candidate = raw, Since = t, Committed = raw };
                return raw;
            }

            if (raw == entry.Committed)
            {
                entry.Candidate = raw;
                entry.Since = t;
                return raw;
            }

            if (raw != entry.Candidate)
            {
                entry.Candidate = raw;
                entry.Since = t;
                return entry.Committed;
            }

            if (t - entry.Since >= holdSeconds)
            {
                entry.Committed = raw;
                return raw;
            }

            return entry.Committed;
        }

        private static (JointStatus status, float deviation, bool isLow) ComputeStatus(
            float measured, float min, float max, float margin)
        {
            if (measured >= min && measured <= max)
                return (JointStatus.Green, 0f, false);
            if (measured < min)
            {
                float dev = min - measured;
                return (dev <= margin ? JointStatus.Yellow : JointStatus.Red, dev, true);
            }
            float highDev = measured - max;
            return (highDev <= margin ? JointStatus.Yellow : JointStatus.Red, highDev, false);
        }

        private static float MeasureMetric(RuleCheck check, PoseFrame frame, CoreJoint[] joints, PoseSide side)
        {
            switch (check.Metric)
            {
                case "joint_angle":
                    return PoseMath.JointAngleDeg(frame[joints[0]].Position, frame[joints[1]].Position, frame[joints[2]].Position);

                case "axis_tilt":
                    var a = joints[0] is CoreJoint.LeftHip or CoreJoint.RightHip
                        ? PoseMath.Midpoint(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.RightHip].Position)
                        : frame[joints[0]].Position;
                    var b = joints[1] is CoreJoint.LeftShoulder or CoreJoint.RightShoulder
                        ? PoseMath.Midpoint(frame[CoreJoint.LeftShoulder].Position, frame[CoreJoint.RightShoulder].Position)
                        : frame[joints[1]].Position;
                    return PoseMath.AxisTiltDeg(a, b, check.Axis ?? "vertical", true);

                case "knee_valgus":
                    float lv = PoseMath.KneeValgusDeg(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.LeftKnee].Position, frame[CoreJoint.LeftAnkle].Position, true);
                    float rv = PoseMath.KneeValgusDeg(frame[CoreJoint.RightHip].Position, frame[CoreJoint.RightKnee].Position, frame[CoreJoint.RightAnkle].Position, false);
                    return MathF.Max(lv, rv);

                case "arm_level":
                    var dw = frame[CoreJoint.LeftWrist].Position - frame[CoreJoint.RightWrist].Position;
                    return MathF.Abs(MathF.Atan2(dw.Y, MathF.Max(0.01f, MathF.Sqrt(dw.X * dw.X + dw.Z * dw.Z))) * PoseMath.RadToDeg);

                case "hip_level":
                    var dh = frame[CoreJoint.LeftHip].Position - frame[CoreJoint.RightHip].Position;
                    return MathF.Abs(MathF.Atan2(dh.Y, MathF.Max(0.01f, MathF.Sqrt(dh.X * dh.X + dh.Z * dh.Z))) * PoseMath.RadToDeg);

                case "knee_turnout":
                    var hip = side == PoseSide.Left ? frame[CoreJoint.LeftHip].Position : frame[CoreJoint.RightHip].Position;
                    var knee = side == PoseSide.Left ? frame[CoreJoint.LeftKnee].Position : frame[CoreJoint.RightKnee].Position;
                    var dir = knee - hip;
                    return MathF.Atan2(MathF.Abs(dir.X), MathF.Max(0.001f, MathF.Abs(dir.Z))) * PoseMath.RadToDeg;

                default:
                    return 0f;
            }
        }

        private static CoreJoint ResolveJoint(CoreJoint joint, string sideBound, PoseSide detectedSide)
        {
            if (sideBound == "none" || detectedSide == PoseSide.None) return joint;
            bool useLeft = sideBound == "active" ? detectedSide == PoseSide.Left : detectedSide == PoseSide.Right;
            string name = joint.ToString();
            if (useLeft && name.StartsWith("Right")) return Enum.Parse<CoreJoint>("Left" + name.Substring(5));
            if (!useLeft && name.StartsWith("Left")) return Enum.Parse<CoreJoint>("Right" + name.Substring(4));
            return joint;
        }
    }
}
