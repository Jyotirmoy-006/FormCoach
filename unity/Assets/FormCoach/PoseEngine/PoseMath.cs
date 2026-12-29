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

        /// <summary>
        /// Builds the Personal Ghost ("you, done right") using calibrated bone lengths
        /// and aligns its hip midpoint directly onto the live user's hip midpoint.
        /// </summary>
        public static Vector3[] BuildPersonalGhost(
            PoseFrame liveFrame,
            string pose,
            PoseSide side,
            CalibratedBones bones,
            float squatDepth = 0.92f)
        {
            var b = ClampProportions(bones ?? new CalibratedBones());
            var ghost = new Vector3[PoseFrame.CoreJointCount];
            float halfHip = b.HipWidth * 0.5f;
            float halfSh = b.ShoulderWidth * 0.5f;

            void Set(CoreJoint j, Vector3 p) => ghost[(int)j] = p;

            if (pose == "warrior2")
            {
                int dir = side == PoseSide.Left ? 1 : -1;
                float kneeDeg = 95f;
                float flexRad = (180f - kneeDeg) * DegToRad;
                float kneeY = 0.06f + b.Shin;
                float hipY = kneeY + MathF.Cos(flexRad) * b.Thigh;
                float kneeX = dir * (halfHip + MathF.Sin(flexRad) * b.Thigh);
                float shY = hipY + b.TorsoLength;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, hipY, 0f));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, hipY, 0f));
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, shY, 0f));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, shY, 0f));
                Set(CoreJoint.Nose, new Vector3(0f, shY + b.HeadOffset, 0.03f));
                Set(CoreJoint.LeftElbow, new Vector3(halfSh + b.UpperArm, shY, 0f));
                Set(CoreJoint.LeftWrist, new Vector3(halfSh + b.UpperArm + b.Forearm, shY, 0f));
                Set(CoreJoint.RightElbow, new Vector3(-halfSh - b.UpperArm, shY, 0f));
                Set(CoreJoint.RightWrist, new Vector3(-halfSh - b.UpperArm - b.Forearm, shY, 0f));

                if (dir == 1)
                {
                    Set(CoreJoint.LeftKnee, new Vector3(kneeX, kneeY, 0.04f));
                    Set(CoreJoint.LeftAnkle, new Vector3(kneeX, 0.06f, 0.04f));
                    Set(CoreJoint.RightKnee, new Vector3(-0.40f, (hipY + 0.06f) * 0.5f, 0f));
                    Set(CoreJoint.RightAnkle, new Vector3(-0.65f, 0.06f, 0f));
                }
                else
                {
                    Set(CoreJoint.RightKnee, new Vector3(kneeX, kneeY, 0.04f));
                    Set(CoreJoint.RightAnkle, new Vector3(kneeX, 0.06f, 0.04f));
                    Set(CoreJoint.LeftKnee, new Vector3(0.40f, (hipY + 0.06f) * 0.5f, 0f));
                    Set(CoreJoint.LeftAnkle, new Vector3(0.65f, 0.06f, 0f));
                }
                Set(CoreJoint.LeftHeel, ghost[(int)CoreJoint.LeftAnkle] - new Vector3(0f, 0.03f, 0.04f));
                Set(CoreJoint.RightHeel, ghost[(int)CoreJoint.RightAnkle] - new Vector3(0f, 0.03f, 0.04f));
                Set(CoreJoint.LeftFootIndex, ghost[(int)CoreJoint.LeftAnkle] + new Vector3(0f, -0.04f, 0.12f));
                Set(CoreJoint.RightFootIndex, ghost[(int)CoreJoint.RightAnkle] + new Vector3(0f, -0.04f, 0.12f));
            }
            else if (pose == "tree")
            {
                int dir = side == PoseSide.Left ? 1 : -1;
                float hipY = 0.06f + b.Shin + b.Thigh;
                float shY = hipY + b.TorsoLength;
                float rad = 76f * DegToRad;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, hipY, 0f));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, hipY, 0f));
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, shY, 0f));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, shY, 0f));
                Set(CoreJoint.Nose, new Vector3(0f, shY + b.HeadOffset, 0.03f));
                Set(CoreJoint.LeftElbow, new Vector3(halfSh, shY - b.UpperArm, 0.10f));
                Set(CoreJoint.RightElbow, new Vector3(-halfSh, shY - b.UpperArm, 0.10f));
                Set(CoreJoint.LeftWrist, new Vector3(0.03f, shY - b.UpperArm * 0.5f, 0.25f));
                Set(CoreJoint.RightWrist, new Vector3(-0.03f, shY - b.UpperArm * 0.5f, 0.25f));

                var standingKnee = dir == 1 ? CoreJoint.RightKnee : CoreJoint.LeftKnee;
                var standingAnkle = dir == 1 ? CoreJoint.RightAnkle : CoreJoint.LeftAnkle;
                var raisedKnee = dir == 1 ? CoreJoint.LeftKnee : CoreJoint.RightKnee;
                var raisedAnkle = dir == 1 ? CoreJoint.LeftAnkle : CoreJoint.RightAnkle;

                Set(standingKnee, new Vector3(-dir * halfHip, 0.06f + b.Shin, 0f));
                Set(standingAnkle, new Vector3(-dir * halfHip, 0.06f, 0f));
                Set(raisedKnee, new Vector3(dir * (halfHip + MathF.Sin(rad) * b.Thigh * 0.9f), hipY - 0.10f, MathF.Cos(rad) * b.Thigh * 0.9f));
                Set(raisedAnkle, new Vector3(-dir * 0.06f, hipY - b.Thigh * 0.72f, 0.02f));
                Set(CoreJoint.LeftHeel, ghost[(int)CoreJoint.LeftAnkle]);
                Set(CoreJoint.RightHeel, ghost[(int)CoreJoint.RightAnkle]);
                Set(CoreJoint.LeftFootIndex, ghost[(int)CoreJoint.LeftAnkle] + new Vector3(0f, -0.02f, 0.08f));
                Set(CoreJoint.RightFootIndex, ghost[(int)CoreJoint.RightAnkle] + new Vector3(0f, -0.02f, 0.08f));
            }
            else
            {
                float d = Math.Clamp(squatDepth, 0f, 1f);
                float hRad = (2f + 66f * d) * DegToRad;
                float sRad = (18f * d) * DegToRad;
                float tRad = (3f + 22f * d) * DegToRad;
                float stanceHalf = halfHip + 0.05f;

                float ankleY = 0.06f;
                float kneeY = ankleY + MathF.Cos(sRad) * b.Shin;
                float kneeZ = MathF.Sin(sRad) * b.Shin;
                float hipY = kneeY + MathF.Cos(hRad) * b.Thigh;
                float hipZ = kneeZ - MathF.Sin(hRad) * b.Thigh;
                float shY = hipY + MathF.Cos(tRad) * b.TorsoLength;
                float shZ = hipZ + MathF.Sin(tRad) * b.TorsoLength;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, hipY, hipZ));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, hipY, hipZ));
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, shY, shZ));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, shY, shZ));
                Set(CoreJoint.Nose, new Vector3(0f, shY + b.HeadOffset, shZ + 0.02f));
                Set(CoreJoint.LeftElbow, new Vector3(halfSh, shY - 0.1f, shZ + b.UpperArm));
                Set(CoreJoint.RightElbow, new Vector3(-halfSh, shY - 0.1f, shZ + b.UpperArm));
                Set(CoreJoint.LeftWrist, new Vector3(halfSh, shY - 0.1f, shZ + b.UpperArm + b.Forearm));
                Set(CoreJoint.RightWrist, new Vector3(-halfSh, shY - 0.1f, shZ + b.UpperArm + b.Forearm));
                Set(CoreJoint.LeftKnee, new Vector3(stanceHalf, kneeY, kneeZ));
                Set(CoreJoint.RightKnee, new Vector3(-stanceHalf, kneeY, kneeZ));
                Set(CoreJoint.LeftAnkle, new Vector3(stanceHalf, ankleY, 0f));
                Set(CoreJoint.RightAnkle, new Vector3(-stanceHalf, ankleY, 0f));
                Set(CoreJoint.LeftHeel, new Vector3(stanceHalf, 0.025f, -0.05f));
                Set(CoreJoint.RightHeel, new Vector3(-stanceHalf, 0.025f, -0.05f));
                Set(CoreJoint.LeftFootIndex, new Vector3(stanceHalf, 0.015f, Math.Max(0.13f, b.Foot * 0.55f)));
                Set(CoreJoint.RightFootIndex, new Vector3(-stanceHalf, 0.015f, Math.Max(0.13f, b.Foot * 0.55f)));
            }

            if (liveFrame != null)
            {
                Vector3 liveHip = Midpoint(liveFrame[CoreJoint.LeftHip].Position, liveFrame[CoreJoint.RightHip].Position);
                Vector3 ghostHip = Midpoint(ghost[(int)CoreJoint.LeftHip], ghost[(int)CoreJoint.RightHip]);
                Vector3 offset = liveHip - ghostHip;
                for (int i = 0; i < ghost.Length; i++)
                {
                    ghost[i] += offset;
                }
            }
            return ghost;
        }
    }
}
