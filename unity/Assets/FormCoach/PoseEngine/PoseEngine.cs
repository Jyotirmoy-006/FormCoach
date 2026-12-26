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
        private readonly Dictionary<string, DebounceEntry> _debounce = new Dictionary<string, DebounceEntry>();
        private readonly Dictionary<string, JointStatus> _previousStatuses = new Dictionary<string, JointStatus>();

        private PoseFrame? _smoothed;
        private SquatPhase _squatPhase = SquatPhase.Standing;
        private int _repCount;
        private float _minKneeInRep = 180f;
        private int _worstInRepScore = 101;
        private WorstMomentSnapshot? _worstSnapshot;

        public CalibratedBones Bones { get; private set; } = new CalibratedBones();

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
            _previousStatuses.Clear();
            _squatPhase = SquatPhase.Standing;
            _repCount = 0;
            _minKneeInRep = 180f;
            _worstInRepScore = 101;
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

            return frame[CoreJoint.LeftAnkle].Position.Y > frame[CoreJoint.RightAnkle].Position.Y
                ? PoseSide.Left
                : PoseSide.Right;
        }

        public PoseEvaluation Evaluate(PoseFrame rawFrame, PoseRuleSet rule, bool disableSmoothing = false)
        {
            PoseFrame frame = disableSmoothing ? rawFrame : Smooth(rawFrame);
            PoseSide side = rule.AutoDetectSide ? DetectActiveSide(frame, rule.Pose) : PoseSide.None;
            float t = frame.TimestampSeconds;

            JointStatus[] jointStatuses = new JointStatus[PoseFrame.CoreJointCount];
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

            List<JointEvaluation> evals = new List<JointEvaluation>(rule.Checks.Length);
            List<PoseEvent> events = new List<PoseEvent>();

            for (int ci = 0; ci < rule.Checks.Length; ci++)
            {
                RuleCheck check = rule.Checks[ci];
                CoreJoint[] resolvedJoints = new CoreJoint[check.Joints.Length];
                for (int ji = 0; ji < check.Joints.Length; ji++)
                {
                    resolvedJoints[ji] = ResolveJoint((CoreJoint)Enum.Parse(typeof(CoreJoint), check.Joints[ji]), check.SideBound, side);
                }
                CoreJoint anchor = ResolveJoint((CoreJoint)Enum.Parse(typeof(CoreJoint), check.AnchorJoint), check.SideBound, side);

                bool occluded = false;
                for (int ji = 0; ji < resolvedJoints.Length; ji++)
                {
                    if (frame[resolvedJoints[ji]].Confidence < rule.ConfidenceThreshold)
                    {
                        occluded = true;
                        break;
                    }
                }

                JointStatus previousCommitted;
                bool hasPrevious = _previousStatuses.TryGetValue(check.Id, out previousCommitted);

                if (occluded)
                {
                    JointStatus occStatus = ApplyDebounce(check.Id, JointStatus.LowConfidence, t, 0.05f);
                    jointStatuses[(int)anchor] = JointStatus.LowConfidence;

                    if (occStatus == JointStatus.LowConfidence && (!hasPrevious || previousCommitted != JointStatus.LowConfidence))
                    {
                        events.Add(new PoseEvent
                        {
                            Type = PoseEventType.NeedVisibility,
                            TimestampSeconds = t,
                            CheckId = check.Id,
                            Joint = anchor,
                            Message = "Cannot see " + anchor + " clearly."
                        });
                    }
                    _previousStatuses[check.Id] = occStatus;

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
                        Status = occStatus,
                        Priority = check.Priority,
                        DeviationDeg = 0f,
                        Side = side
                    });
                    continue;
                }

                float measured = MeasureMetric(check, frame, resolvedJoints, side);
                StatusResult statusResult = ComputeStatus(measured, check.TargetMin, check.TargetMax, check.Margin);
                JointStatus debounced = ApplyDebounce(check.Id, statusResult.Status, t, rule.HoldDebounceSeconds);

                // Emit CheckFixed when a check transitions from Yellow/Red -> Green
                if (hasPrevious && (previousCommitted == JointStatus.Yellow || previousCommitted == JointStatus.Red) && debounced == JointStatus.Green)
                {
                    events.Add(new PoseEvent
                    {
                        Type = PoseEventType.CheckFixed,
                        TimestampSeconds = t,
                        CheckId = check.Id,
                        Joint = anchor,
                        Message = check.Label + " fixed."
                    });
                }
                _previousStatuses[check.Id] = debounced;

                JointStatus existingColor = jointStatuses[(int)anchor];
                if (debounced == JointStatus.Red || (debounced == JointStatus.Yellow && existingColor != JointStatus.Red))
                {
                    jointStatuses[(int)anchor] = debounced;
                }

                Vector3? arrow = null;
                if (debounced != JointStatus.Green)
                {
                    float[] arr = statusResult.IsLow ? check.ArrowDirectionLow : check.ArrowDirectionHigh;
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
                    RawStatus = statusResult.Status,
                    Status = debounced,
                    Priority = check.Priority,
                    DeviationDeg = statusResult.Deviation,
                    Tip = debounced == JointStatus.Green ? null : (statusResult.IsLow ? check.TipLow : check.TipHigh),
                    ArrowDirection = arrow,
                    Side = side
                });
            }

            float meanKnee = 0.5f * (
                PoseMath.JointAngleDeg(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.LeftKnee].Position, frame[CoreJoint.LeftAnkle].Position) +
                PoseMath.JointAngleDeg(frame[CoreJoint.RightHip].Position, frame[CoreJoint.RightKnee].Position, frame[CoreJoint.RightAnkle].Position));

            // Score from evaluated (visible) checks
            List<JointEvaluation> judged = evals.Where(e => e.Status != JointStatus.LowConfidence).ToList();
            int score = 100;
            if (judged.Count > 0)
            {
                float total = 0f;
                for (int i = 0; i < judged.Count; i++)
                {
                    JointEvaluation e = judged[i];
                    if (e.Status == JointStatus.Green) total += 100f;
                    else if (e.Status == JointStatus.Yellow) total += MathF.Max(55f, 85f - e.DeviationDeg * 1.1f);
                    else total += MathF.Max(15f, 55f - e.DeviationDeg * 1.4f);
                }
                score = (int)MathF.Round(total / judged.Count);
            }

            // Squat rep state machine: Standing -> GoingDown -> Bottom -> ComingUp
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
                            events.Add(new PoseEvent
                            {
                                Type = PoseEventType.RepCompleted,
                                TimestampSeconds = t,
                                RepCount = _repCount,
                                Score = score,
                                Message = "Rep " + _repCount + " complete."
                            });
                        }
                        else if (meanKnee < _minKneeInRep + 5f)
                        {
                            _squatPhase = SquatPhase.Bottom;
                        }
                        break;
                }
            }

            // Build Personal Ghost pose on the user's calibrated bone lengths aligned to live hips
            Vector3 liveHipMid = PoseMath.Midpoint(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.RightHip].Position);
            float ghostDepth = rule.Pose == "squat" ? Math.Clamp((175f - meanKnee) / 88f, 0.08f, 1f) : 1f;
            Vector3[] ghostPose = PoseMath.BuildPersonalGhost(rule.Pose, Bones, side, liveHipMid, ghostDepth);

            JointEvaluation? activeTip = (rule.Pose == "squat" && _squatPhase == SquatPhase.Standing)
                ? null
                : evals
                    .Where(e => e.Status == JointStatus.Red || e.Status == JointStatus.Yellow)
                    .OrderBy(e => e.Status == JointStatus.Red ? 0 : 1)
                    .ThenBy(e => e.Priority)
                    .FirstOrDefault();

            bool inEvalWindow = rule.Pose != "squat" || _squatPhase == SquatPhase.Bottom || _squatPhase == SquatPhase.GoingDown;
            if (inEvalWindow && activeTip != null && score <= _worstInRepScore)
            {
                _worstInRepScore = score;
                Vector3[] ghostCopy = new Vector3[ghostPose.Length];
                Array.Copy(ghostPose, ghostCopy, ghostPose.Length);

                _worstSnapshot = new WorstMomentSnapshot
                {
                    Frame = frame.Clone(),
                    GhostPose = ghostCopy,
                    Score = score,
                    TimestampSeconds = t,
                    Side = side,
                    Evaluations = evals.ToArray(),
                    ActiveTip = activeTip,
                    RepNumber = rule.Pose == "squat" ? (int?)(_repCount + 1) : null
                };
            }

            if (repCompleted)
            {
                _worstInRepScore = 101;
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
                GhostPose = ghostPose,
                Events = events,
                WorstMoment = _worstSnapshot,
                LowConfidenceCount = lowConfCount
            };
        }

        private PoseFrame Smooth(PoseFrame frame)
        {
            if (_smoothed == null || frame.TimestampSeconds < _smoothed.TimestampSeconds)
            {
                _smoothed = frame.Clone();
                return _smoothed;
            }

            JointSample[] next = new JointSample[PoseFrame.CoreJointCount];
            for (int i = 0; i < PoseFrame.CoreJointCount; i++)
            {
                JointSample prev = _smoothed.Joints[i];
                JointSample curr = frame.Joints[i];
                next[i] = new JointSample(Vector3.Lerp(prev.Position, curr.Position, _smoothingAlpha), curr.Confidence);
            }

            _smoothed = new PoseFrame(frame.TimestampSeconds, frame.IsValid, next);
            return _smoothed;
        }

        private JointStatus ApplyDebounce(string checkId, JointStatus raw, float t, float holdSeconds)
        {
            DebounceEntry entry;
            if (!_debounce.TryGetValue(checkId, out entry))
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

        private readonly struct StatusResult
        {
            public readonly JointStatus Status;
            public readonly float Deviation;
            public readonly bool IsLow;

            public StatusResult(JointStatus status, float deviation, bool isLow)
            {
                Status = status;
                Deviation = deviation;
                IsLow = isLow;
            }
        }

        private static StatusResult ComputeStatus(float measured, float min, float max, float margin)
        {
            if (measured >= min && measured <= max) return new StatusResult(JointStatus.Green, 0f, false);
            if (measured < min)
            {
                float dev = min - measured;
                return new StatusResult(dev <= margin ? JointStatus.Yellow : JointStatus.Red, dev, true);
            }
            float highDev = measured - max;
            return new StatusResult(highDev <= margin ? JointStatus.Yellow : JointStatus.Red, highDev, false);
        }

        private static float MeasureMetric(RuleCheck check, PoseFrame frame, CoreJoint[] joints, PoseSide side)
        {
            switch (check.Metric)
            {
                case "joint_angle":
                    return PoseMath.JointAngleDeg(frame[joints[0]].Position, frame[joints[1]].Position, frame[joints[2]].Position);

                case "axis_tilt":
                    Vector3 a = (joints[0] == CoreJoint.LeftHip || joints[0] == CoreJoint.RightHip)
                        ? PoseMath.Midpoint(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.RightHip].Position)
                        : frame[joints[0]].Position;
                    Vector3 b = (joints[1] == CoreJoint.LeftShoulder || joints[1] == CoreJoint.RightShoulder)
                        ? PoseMath.Midpoint(frame[CoreJoint.LeftShoulder].Position, frame[CoreJoint.RightShoulder].Position)
                        : frame[joints[1]].Position;
                    return PoseMath.AxisTiltDeg(a, b, check.Axis ?? "vertical", true);

                case "knee_valgus":
                    float lv = PoseMath.KneeValgusDeg(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.LeftKnee].Position, frame[CoreJoint.LeftAnkle].Position, true);
                    float rv = PoseMath.KneeValgusDeg(frame[CoreJoint.RightHip].Position, frame[CoreJoint.RightKnee].Position, frame[CoreJoint.RightAnkle].Position, false);
                    return MathF.Max(lv, rv);

                case "arm_level":
                    Vector3 dw = frame[CoreJoint.LeftWrist].Position - frame[CoreJoint.RightWrist].Position;
                    return MathF.Abs(MathF.Atan2(dw.Y, MathF.Max(0.01f, MathF.Sqrt(dw.X * dw.X + dw.Z * dw.Z))) * PoseMath.RadToDeg);

                case "hip_level":
                    Vector3 dh = frame[CoreJoint.LeftHip].Position - frame[CoreJoint.RightHip].Position;
                    return MathF.Abs(MathF.Atan2(dh.Y, MathF.Max(0.01f, MathF.Sqrt(dh.X * dh.X + dh.Z * dh.Z))) * PoseMath.RadToDeg);

                case "knee_turnout":
                    Vector3 hip = side == PoseSide.Left ? frame[CoreJoint.LeftHip].Position : frame[CoreJoint.RightHip].Position;
                    Vector3 knee = side == PoseSide.Left ? frame[CoreJoint.LeftKnee].Position : frame[CoreJoint.RightKnee].Position;
                    Vector3 dir = knee - hip;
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
            if (useLeft && name.StartsWith("Right")) return (CoreJoint)Enum.Parse(typeof(CoreJoint), "Left" + name.Substring(5));
            if (!useLeft && name.StartsWith("Left")) return (CoreJoint)Enum.Parse(typeof(CoreJoint), "Right" + name.Substring(4));
            return joint;
        }
    }
}
