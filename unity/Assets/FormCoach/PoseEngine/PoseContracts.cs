using System;
using System.Collections.Generic;
using System.Numerics;
using Newtonsoft.Json;

namespace FormCoach.PoseEngine
{
    public enum CoreJoint
    {
        Nose = 0,
        LeftShoulder = 1,
        RightShoulder = 2,
        LeftElbow = 3,
        RightElbow = 4,
        LeftWrist = 5,
        RightWrist = 6,
        LeftHip = 7,
        RightHip = 8,
        LeftKnee = 9,
        RightKnee = 10,
        LeftAnkle = 11,
        RightAnkle = 12,
        LeftHeel = 13,
        RightHeel = 14,
        LeftFootIndex = 15,
        RightFootIndex = 16
    }

    public enum JointStatus
    {
        Green,
        Yellow,
        Red,
        LowConfidence
    }

    public enum PoseSide
    {
        None,
        Left,
        Right
    }

    public enum SquatPhase
    {
        Standing,
        GoingDown,
        Bottom,
        ComingUp
    }

    public enum PoseEventType
    {
        RepCompleted,
        CheckFixed,
        NeedVisibility
    }

    public sealed class PoseEvent
    {
        public PoseEventType Type { get; set; }
        public float TimestampSeconds { get; set; }
        public string CheckId { get; set; } = string.Empty;
        public CoreJoint? Joint { get; set; }
        public int RepCount { get; set; }
        public int Score { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public readonly struct JointSample
    {
        public Vector3 Position { get; }
        public float Confidence { get; }

        public JointSample(Vector3 position, float confidence)
        {
            Position = position;
            Confidence = Math.Clamp(confidence, 0f, 1f);
        }
    }

    public sealed class PoseFrame
    {
        public const int CoreJointCount = 17;

        public float TimestampSeconds { get; }
        public bool IsValid { get; }
        public JointSample[] Joints { get; }

        public PoseFrame(float timestampSeconds, bool isValid, JointSample[] joints)
        {
            if (joints == null || joints.Length != CoreJointCount)
            {
                throw new ArgumentException("Expected exactly " + CoreJointCount + " core joints.", nameof(joints));
            }

            TimestampSeconds = timestampSeconds;
            IsValid = isValid;
            Joints = joints;
        }

        public JointSample this[CoreJoint joint]
        {
            get { return Joints[(int)joint]; }
        }

        public PoseFrame Clone()
        {
            JointSample[] copy = new JointSample[CoreJointCount];
            Array.Copy(Joints, copy, CoreJointCount);
            return new PoseFrame(TimestampSeconds, IsValid, copy);
        }
    }

    /// <summary>Matches docs/CONTRACT.md NDJSON message streamed on TCP port 7777.</summary>
    public sealed class BridgeMessageDto
    {
        [JsonProperty("t")]
        public float TimestampSeconds { get; set; }

        [JsonProperty("ok")]
        public bool Ok { get; set; }

        [JsonProperty("world")]
        public float[][] World { get; set; } = Array.Empty<float[]>();

        [JsonProperty("vis")]
        public float[] Vis { get; set; } = Array.Empty<float>();
    }

    /// <summary>Matches docs/CONTRACT.md Recorded Clip JSON schema v1.</summary>
    public sealed class RecordedClipDto
    {
        [JsonProperty("version")]
        public int Version { get; set; }

        [JsonProperty("source")]
        public string Source { get; set; } = "mediapipe-pose-landmarker-full";

        [JsonProperty("pose")]
        public string Pose { get; set; } = string.Empty;

        [JsonProperty("label")]
        public string Label { get; set; } = string.Empty;

        [JsonProperty("side")]
        public string Side { get; set; } = "none";

        [JsonProperty("view")]
        public string View { get; set; } = "side";

        [JsonProperty("fps")]
        public float Fps { get; set; } = 30f;

        [JsonProperty("joints")]
        public string[] Joints { get; set; } = Array.Empty<string>();

        [JsonProperty("frames")]
        public BridgeMessageDto[] Frames { get; set; } = Array.Empty<BridgeMessageDto>();
    }

    public sealed class RuleCheck
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("label")]
        public string Label { get; set; } = string.Empty;

        [JsonProperty("metric")]
        public string Metric { get; set; } = "joint_angle";

        [JsonProperty("joints")]
        public string[] Joints { get; set; } = Array.Empty<string>();

        [JsonProperty("anchorJoint")]
        public string AnchorJoint { get; set; } = "LeftKnee";

        [JsonProperty("axis")]
        public string? Axis { get; set; }

        [JsonProperty("sideBound")]
        public string SideBound { get; set; } = "none";

        [JsonProperty("targetMin")]
        public float TargetMin { get; set; }

        [JsonProperty("targetMax")]
        public float TargetMax { get; set; }

        [JsonProperty("margin")]
        public float Margin { get; set; }

        [JsonProperty("priority")]
        public int Priority { get; set; } = 1;

        [JsonProperty("tipLow")]
        public string TipLow { get; set; } = string.Empty;

        [JsonProperty("tipHigh")]
        public string TipHigh { get; set; } = string.Empty;

        [JsonProperty("arrowDirectionLow")]
        public float[] ArrowDirectionLow { get; set; } = new float[] { 0f, 1f, 0f };

        [JsonProperty("arrowDirectionHigh")]
        public float[] ArrowDirectionHigh { get; set; } = new float[] { 0f, -1f, 0f };
    }

    public sealed class PoseRuleSet
    {
        [JsonProperty("version")]
        public int Version { get; set; } = 1;

        [JsonProperty("pose")]
        public string Pose { get; set; } = string.Empty;

        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("type")]
        public string Type { get; set; } = "static";

        [JsonProperty("cameraView")]
        public string CameraView { get; set; } = "front";

        [JsonProperty("autoDetectSide")]
        public bool AutoDetectSide { get; set; }

        [JsonProperty("confidenceThreshold")]
        public float ConfidenceThreshold { get; set; } = 0.6f;

        [JsonProperty("holdDebounceSeconds")]
        public float HoldDebounceSeconds { get; set; } = 0.18f;

        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("checks")]
        public RuleCheck[] Checks { get; set; } = Array.Empty<RuleCheck>();
    }

    public sealed class CalibratedBones
    {
        public float ShoulderWidth { get; set; } = 0.40f;
        public float HipWidth { get; set; } = 0.24f;
        public float TorsoLength { get; set; } = 0.50f;
        public float UpperArm { get; set; } = 0.30f;
        public float Forearm { get; set; } = 0.26f;
        public float Thigh { get; set; } = 0.43f;
        public float Shin { get; set; } = 0.41f;
        public float Foot { get; set; } = 0.16f;
        public float HeadOffset { get; set; } = 0.19f;
        public bool IsCalibrated { get; set; }
        public int SampleCount { get; set; }
    }

    public sealed class JointEvaluation
    {
        public string CheckId { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public CoreJoint AnchorJoint { get; set; }
        public CoreJoint[] Joints { get; set; } = Array.Empty<CoreJoint>();
        public float MeasuredDeg { get; set; }
        public float TargetMin { get; set; }
        public float TargetMax { get; set; }
        public float Margin { get; set; }
        public JointStatus RawStatus { get; set; }
        public JointStatus Status { get; set; }
        public int Priority { get; set; }
        public float DeviationDeg { get; set; }
        public string? Tip { get; set; }
        public Vector3? ArrowDirection { get; set; }
        public PoseSide Side { get; set; }
    }

    public sealed class WorstMomentSnapshot
    {
        public PoseFrame Frame { get; set; } = null!;
        public Vector3[] GhostPose { get; set; } = new Vector3[PoseFrame.CoreJointCount];
        public int Score { get; set; }
        public float TimestampSeconds { get; set; }
        public PoseSide Side { get; set; }
        public IReadOnlyList<JointEvaluation> Evaluations { get; set; } = Array.Empty<JointEvaluation>();
        public JointEvaluation? ActiveTip { get; set; }
        public int? RepNumber { get; set; }
    }

    public sealed class PoseEvaluation
    {
        public string Pose { get; set; } = string.Empty;
        public float TimestampSeconds { get; set; }
        public PoseSide DetectedSide { get; set; }
        public SquatPhase SquatPhase { get; set; }
        public int RepCount { get; set; }
        public int Score { get; set; }
        public JointStatus[] JointStatuses { get; set; } = new JointStatus[PoseFrame.CoreJointCount];
        public IReadOnlyList<JointEvaluation> Evaluations { get; set; } = Array.Empty<JointEvaluation>();
        public JointEvaluation? ActiveTip { get; set; }
        /// <summary>Reference/Personal Ghost positions rebuilt on the user's calibrated bone lengths and aligned to live hips.</summary>
        public Vector3[] GhostPose { get; set; } = new Vector3[PoseFrame.CoreJointCount];
        /// <summary>Discrete feedback events emitted on this frame (RepCompleted, CheckFixed, NeedVisibility).</summary>
        public IReadOnlyList<PoseEvent> Events { get; set; } = Array.Empty<PoseEvent>();
        public WorstMomentSnapshot? WorstMoment { get; set; }
        public int LowConfidenceCount { get; set; }
    }

    /// <summary>Maps MediaPipe Pose Landmarker (33 landmarks) into the 17 core joints.</summary>
    public static class MediaPipeMapper
    {
        public static readonly int[] MediaPipeIndices = new int[]
        {
            0,  // Nose
            11, // LeftShoulder
            12, // RightShoulder
            13, // LeftElbow
            14, // RightElbow
            15, // LeftWrist
            16, // RightWrist
            23, // LeftHip
            24, // RightHip
            25, // LeftKnee
            26, // RightKnee
            27, // LeftAnkle
            28, // RightAnkle
            29, // LeftHeel
            30, // RightHeel
            31, // LeftFootIndex
            32  // RightFootIndex
        };

        public static PoseFrame ToPoseFrame(BridgeMessageDto msg)
        {
            JointSample[] joints = new JointSample[PoseFrame.CoreJointCount];
            bool valid = msg != null && msg.Ok && msg.World != null && msg.Vis != null && msg.World.Length >= 33 && msg.Vis.Length >= 33;

            for (int i = 0; i < PoseFrame.CoreJointCount; i++)
            {
                int mp = MediaPipeIndices[i];
                if (valid && msg!.World[mp] != null && msg.World[mp].Length >= 3)
                {
                    float[] p = msg.World[mp];
                    joints[i] = new JointSample(new Vector3(p[0], p[1], p[2]), msg.Vis[mp]);
                }
                else
                {
                    joints[i] = new JointSample(Vector3.Zero, 0f);
                }
            }

            float ts = msg != null ? msg.TimestampSeconds : 0f;
            return new PoseFrame(ts, valid, joints);
        }
    }
}
