using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Serialization;

namespace FormCoach.PoseEngine;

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
        if (joints is null || joints.Length != CoreJointCount)
            throw new ArgumentException($"Expected exactly {CoreJointCount} core joints.", nameof(joints));

        TimestampSeconds = timestampSeconds;
        IsValid = isValid;
        Joints = joints;
    }

    public JointSample this[CoreJoint joint] => Joints[(int)joint];

    public PoseFrame Clone()
    {
        var copy = new JointSample[CoreJointCount];
        Array.Copy(Joints, copy, CoreJointCount);
        return new PoseFrame(TimestampSeconds, IsValid, copy);
    }
}

/// <summary>Matches docs/CONTRACT.md NDJSON message streamed on TCP port 7777.</summary>
public sealed class BridgeMessageDto
{
    [JsonPropertyName("t")]
    public float TimestampSeconds { get; set; }

    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("world")]
    public float[][] World { get; set; } = Array.Empty<float[]>();

    [JsonPropertyName("vis")]
    public float[] Vis { get; set; } = Array.Empty<float>();
}

/// <summary>Matches docs/CONTRACT.md Recorded Clip JSON schema v1.</summary>
public sealed class RecordedClipDto
{
    [JsonPropertyName("version")]
    public int Version { get; set; }

    [JsonPropertyName("source")]
    public string Source { get; set; } = "mediapipe-pose-landmarker-full";

    [JsonPropertyName("pose")]
    public string Pose { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("side")]
    public string Side { get; set; } = "none";

    [JsonPropertyName("view")]
    public string View { get; set; } = "side";

    [JsonPropertyName("fps")]
    public float Fps { get; set; } = 30f;

    [JsonPropertyName("joints")]
    public string[] Joints { get; set; } = Array.Empty<string>();

    [JsonPropertyName("frames")]
    public BridgeMessageDto[] Frames { get; set; } = Array.Empty<BridgeMessageDto>();
}

public sealed class RuleCheck
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("metric")]
    public string Metric { get; set; } = "joint_angle";

    [JsonPropertyName("joints")]
    public string[] Joints { get; set; } = Array.Empty<string>();

    [JsonPropertyName("anchorJoint")]
    public string AnchorJoint { get; set; } = "LeftKnee";

    [JsonPropertyName("axis")]
    public string? Axis { get; set; }

    [JsonPropertyName("sideBound")]
    public string SideBound { get; set; } = "none";

    [JsonPropertyName("targetMin")]
    public float TargetMin { get; set; }

    [JsonPropertyName("targetMax")]
    public float TargetMax { get; set; }

    [JsonPropertyName("margin")]
    public float Margin { get; set; }

    [JsonPropertyName("priority")]
    public int Priority { get; set; } = 1;

    [JsonPropertyName("tipLow")]
    public string TipLow { get; set; } = string.Empty;

    [JsonPropertyName("tipHigh")]
    public string TipHigh { get; set; } = string.Empty;

    [JsonPropertyName("arrowDirectionLow")]
    public float[] ArrowDirectionLow { get; set; } = new[] { 0f, 1f, 0f };

    [JsonPropertyName("arrowDirectionHigh")]
    public float[] ArrowDirectionHigh { get; set; } = new[] { 0f, -1f, 0f };
}

public sealed class PoseRuleSet
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("pose")]
    public string Pose { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "static";

    [JsonPropertyName("cameraView")]
    public string CameraView { get; set; } = "front";

    [JsonPropertyName("autoDetectSide")]
    public bool AutoDetectSide { get; set; }

    [JsonPropertyName("confidenceThreshold")]
    public float ConfidenceThreshold { get; set; } = 0.6f;

    [JsonPropertyName("holdDebounceSeconds")]
    public float HoldDebounceSeconds { get; set; } = 0.18f;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("checks")]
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
    public string CheckId { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public CoreJoint AnchorJoint { get; init; }
    public CoreJoint[] Joints { get; init; } = Array.Empty<CoreJoint>();
    public float MeasuredDeg { get; init; }
    public float TargetMin { get; init; }
    public float TargetMax { get; init; }
    public float Margin { get; init; }
    public JointStatus RawStatus { get; init; }
    public JointStatus Status { get; init; }
    public int Priority { get; init; }
    public float DeviationDeg { get; init; }
    public string? Tip { get; init; }
    public Vector3? ArrowDirection { get; init; }
    public PoseSide Side { get; init; }
}

public sealed class WorstMomentSnapshot
{
    public PoseFrame Frame { get; init; } = null!;
    public int Score { get; init; }
    public float TimestampSeconds { get; init; }
    public PoseSide Side { get; init; }
    public IReadOnlyList<JointEvaluation> Evaluations { get; init; } = Array.Empty<JointEvaluation>();
    public JointEvaluation? ActiveTip { get; init; }
    public int? RepNumber { get; init; }
}

public sealed class PoseEvaluation
{
    public string Pose { get; init; } = string.Empty;
    public float TimestampSeconds { get; init; }
    public PoseSide DetectedSide { get; init; }
    public SquatPhase SquatPhase { get; init; }
    public int RepCount { get; init; }
    public int Score { get; init; }
    public JointStatus[] JointStatuses { get; init; } = new JointStatus[PoseFrame.CoreJointCount];
    public IReadOnlyList<JointEvaluation> Evaluations { get; init; } = Array.Empty<JointEvaluation>();
    public JointEvaluation? ActiveTip { get; init; }
    public WorstMomentSnapshot? WorstMoment { get; init; }
    public int LowConfidenceCount { get; init; }
}

/// <summary>Maps MediaPipe Pose Landmarker (33 landmarks) into the 17 core joints.</summary>
public static class MediaPipeMapper
{
    public static readonly int[] MediaPipeIndices =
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
        var joints = new JointSample[PoseFrame.CoreJointCount];
        bool valid = msg.Ok && msg.World.Length >= 33 && msg.Vis.Length >= 33;

        for (int i = 0; i < PoseFrame.CoreJointCount; i++)
        {
            int mp = MediaPipeIndices[i];
            if (valid && msg.World[mp].Length >= 3)
            {
                var p = msg.World[mp];
                joints[i] = new JointSample(new Vector3(p[0], p[1], p[2]), msg.Vis[mp]);
            }
            else
            {
                joints[i] = new JointSample(Vector3.Zero, 0f);
            }
        }

        return new PoseFrame(msg.TimestampSeconds, valid, joints);
    }
}
