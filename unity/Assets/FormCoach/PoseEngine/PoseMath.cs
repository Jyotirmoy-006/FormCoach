#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;

namespace FormCoach.PoseEngine
{
    public static class PoseMath
    {
        public const float RadToDeg = 180f / MathF.PI;
        public const float DegToRad = MathF.PI / 180f;

        public static Vector3 Midpoint(Vector3 a, Vector3 b) => (a + b) * 0.5f;

        /// <summary>Interior joint angle at vertex B between (A - B) and (C - B), in degrees [0..180].</summary>
        public static float JointAngleDeg(Vector3 a, Vector3 b, Vector3 c)
        {
            var ba = a - b;
            var bc = c - b;
            float la = ba.Length();
            float lc = bc.Length();
            if (la < 1e-6f || lc < 1e-6f) return 180f;

            float cos = Math.Clamp(Vector3.Dot(ba, bc) / (la * lc), -1f, 1f);
            return MathF.Acos(cos) * RadToDeg;
        }

        /// <summary>Angle between segment (a -> b) and world axis (vertical | horizontal | forward).</summary>
        public static float AxisTiltDeg(Vector3 a, Vector3 b, string axis, bool foldTo90 = true)
        {
            var delta = b - a;
            if (delta.LengthSquared() < 1e-10f) return 0f;
            var dir = Vector3.Normalize(delta);

            Vector3 reference = axis switch
            {
                "horizontal" => Vector3.UnitX,
                "forward" => Vector3.UnitZ,
                _ => Vector3.UnitY
            };

            float dot = Math.Clamp(Vector3.Dot(dir, reference), -1f, 1f);
            return MathF.Acos(foldTo90 ? MathF.Abs(dot) : dot) * RadToDeg;
        }

        /// <summary>Positive angle indicates medial knee cave (valgus) toward the midline.</summary>
        public static float KneeValgusDeg(Vector3 hip, Vector3 knee, Vector3 ankle, bool isLeft)
        {
            float denom = MathF.Max(0.05f, hip.Y - ankle.Y);
            float t = Math.Clamp((hip.Y - knee.Y) / denom, 0f, 1f);
            float idealX = hip.X + (ankle.X - hip.X) * t;
            float thighLen = MathF.Max(0.1f, Vector3.Distance(hip, knee));
            float inward = isLeft ? idealX - knee.X : knee.X - idealX;
            return Math.Clamp(MathF.Atan2(inward, thighLen * 0.65f) * RadToDeg, -25f, 45f);
        }

        public static CalibratedBones ClampProportions(CalibratedBones raw) => new()
        {
            ShoulderWidth = Math.Clamp(raw.ShoulderWidth, 0.28f, 0.56f),
            HipWidth = Math.Clamp(raw.HipWidth, 0.16f, 0.38f),
            TorsoLength = Math.Clamp(raw.TorsoLength, 0.36f, 0.68f),
            UpperArm = Math.Clamp(raw.UpperArm, 0.20f, 0.42f),
            Forearm = Math.Clamp(raw.Forearm, 0.18f, 0.38f),
            Thigh = Math.Clamp(raw.Thigh, 0.30f, 0.58f),
            Shin = Math.Clamp(raw.Shin, 0.28f, 0.56f),
            Foot = Math.Clamp(raw.Foot, 0.10f, 0.24f),
            HeadOffset = Math.Clamp(raw.HeadOffset, 0.13f, 0.28f),
            IsCalibrated = raw.IsCalibrated,
            SampleCount = raw.SampleCount
        };

        /// <summary>Averages bone lengths across a 5-second standing calibration window and clamps to human range.</summary>
        public static CalibratedBones CalibrateStanding(IReadOnlyList<PoseFrame> samples)
        {
            if (samples is null || samples.Count == 0)
                return new CalibratedBones();

            var acc = new CalibratedBones();
            int valid = 0;

            foreach (var f in samples)
            {
                if (!f.IsValid) continue;
                var hipMid = Midpoint(f[CoreJoint.LeftHip].Position, f[CoreJoint.RightHip].Position);
                var shMid = Midpoint(f[CoreJoint.LeftShoulder].Position, f[CoreJoint.RightShoulder].Position);

                acc.ShoulderWidth += Vector3.Distance(f[CoreJoint.LeftShoulder].Position, f[CoreJoint.RightShoulder].Position);
                acc.HipWidth += Vector3.Distance(f[CoreJoint.LeftHip].Position, f[CoreJoint.RightHip].Position);
                acc.TorsoLength += Vector3.Distance(hipMid, shMid);
                acc.UpperArm += 0.5f * (
                    Vector3.Distance(f[CoreJoint.LeftShoulder].Position, f[CoreJoint.LeftElbow].Position) +
                    Vector3.Distance(f[CoreJoint.RightShoulder].Position, f[CoreJoint.RightElbow].Position));
                acc.Forearm += 0.5f * (
                    Vector3.Distance(f[CoreJoint.LeftElbow].Position, f[CoreJoint.LeftWrist].Position) +
                    Vector3.Distance(f[CoreJoint.RightElbow].Position, f[CoreJoint.RightWrist].Position));
                acc.Thigh += 0.5f * (
                    Vector3.Distance(f[CoreJoint.LeftHip].Position, f[CoreJoint.LeftKnee].Position) +
                    Vector3.Distance(f[CoreJoint.RightHip].Position, f[CoreJoint.RightKnee].Position));
                acc.Shin += 0.5f * (
                    Vector3.Distance(f[CoreJoint.LeftKnee].Position, f[CoreJoint.LeftAnkle].Position) +
                    Vector3.Distance(f[CoreJoint.RightKnee].Position, f[CoreJoint.RightAnkle].Position));
                acc.Foot += 0.5f * (
                    Vector3.Distance(f[CoreJoint.LeftAnkle].Position, f[CoreJoint.LeftFootIndex].Position) +
                    Vector3.Distance(f[CoreJoint.RightAnkle].Position, f[CoreJoint.RightFootIndex].Position));
                acc.HeadOffset += Vector3.Distance(shMid, f[CoreJoint.Nose].Position);
                valid++;
            }

            if (valid == 0) return new CalibratedBones();

            float inv = 1f / valid;
            acc.ShoulderWidth *= inv;
            acc.HipWidth *= inv;
            acc.TorsoLength *= inv;
            acc.UpperArm *= inv;
            acc.Forearm *= inv;
            acc.Thigh *= inv;
            acc.Shin *= inv;
            acc.Foot *= inv;
            acc.HeadOffset *= inv;
            acc.IsCalibrated = true;
            acc.SampleCount = valid;

            return ClampProportions(acc);
        }
    }
}
