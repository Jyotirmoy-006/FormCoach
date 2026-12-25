// FormCoach shared contract v1 (see docs/CONTRACT.md).
// Pure C#: no UnityEngine references, so it builds in Unity and in a plain .NET test project.
// Changing anything in this folder needs agreement from both sides (engine + app).
using System;

namespace FormCoach.Core
{
    /// <summary>17 body joints used everywhere in FormCoach. Order is fixed; values index arrays.</summary>
    public enum Joint
    {
        Head = 0,        // MediaPipe nose
        Neck = 1,        // midpoint of shoulders (derived)
        LeftShoulder = 2,
        RightShoulder = 3,
        LeftElbow = 4,
        RightElbow = 5,
        LeftWrist = 6,
        RightWrist = 7,
        Pelvis = 8,      // midpoint of hips (derived)
        LeftHip = 9,
        RightHip = 10,
        LeftKnee = 11,
        RightKnee = 12,
        LeftAnkle = 13,
        RightAnkle = 14,
        LeftFoot = 15,   // MediaPipe foot_index
        RightFoot = 16,
    }

    public static class Joints
    {
        public const int Count = 17;
    }

    /// <summary>Minimal 3D vector so the contract has no Unity dependency. Metres.</summary>
    [Serializable]
    public struct Vec3
    {
        public float x, y, z;
        public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static readonly Vec3 Zero = new Vec3(0, 0, 0);
        public override string ToString() => $"({x:0.000}, {y:0.000}, {z:0.000})";
    }

    public enum PoseSource
    {
        Recorded = 0,   // clip file playback
        Simulator = 1,  // presets / sliders (must be labelled "Simulated input" in the UI)
        Bridge = 2,     // live stream from PC/phone over the Sensor Bridge
        PicoBody = 3,   // PICO Motion Trackers (future)
    }

    /// <summary>
    /// One body sample in "FormCoach sensor space" (same handedness as Unity):
    ///   metres, origin at Pelvis, Y = up,
    ///   X = the sensor's right (as seen in the camera image), Z = away from the sensor.
    /// From MediaPipe world landmarks: X = x, Y = -y, Z = z (then re-centre on Pelvis).
    /// The subject may face any direction; the engine uses angles and the Y axis only,
    /// so facing does not matter. Left/right joints are the SUBJECT'S anatomical sides.
    /// Every source adapter converts into this space; no mirroring here (mirroring is an app display choice).
    /// </summary>
    [Serializable]
    public sealed class PoseFrame
    {
        /// <summary>Seconds, monotonic within a session/clip (not wall-clock).</summary>
        public double time;
        public PoseSource source;
        /// <summary>False if no body was detected in this sample; positions are then undefined.</summary>
        public bool valid;
        /// <summary>Length Joints.Count, indexed by (int)Joint.</summary>
        public Vec3[] positions = new Vec3[Joints.Count];
        /// <summary>0..1 per joint; below ConfidencePolicy.MinVisible the joint must not be judged.</summary>
        public float[] confidence = new float[Joints.Count];

        public Vec3 this[Joint j] => positions[(int)j];
    }

    /// <summary>Shared visibility threshold so engine and app agree on "can't see this joint".</summary>
    public static class ConfidencePolicy
    {
        public const float MinVisible = 0.5f;
    }
}
