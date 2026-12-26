using System;
using System.Collections.Generic;
using System.Numerics;

namespace FormCoach.PoseEngine
{
    public static class PoseMath
    {
        public const float RadToDeg = 180f / MathF.PI;
        public const float DegToRad = MathF.PI / 180f;

        public static Vector3 Midpoint(Vector3 a, Vector3 b)
        {
            return (a + b) * 0.5f;
        }

        /// <summary>Interior joint angle at vertex B between (A - B) and (C - B), in degrees [0..180].</summary>
        public static float JointAngleDeg(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ba = a - b;
            Vector3 bc = c - b;
            float la = ba.Length();
            float lc = bc.Length();
            if (la < 1e-6f || lc < 1e-6f) return 180f;

            float cos = Math.Clamp(Vector3.Dot(ba, bc) / (la * lc), -1f, 1f);
            return MathF.Acos(cos) * RadToDeg;
        }

        /// <summary>Angle between segment (a -> b) and world axis (vertical | horizontal | forward).</summary>
        public static float AxisTiltDeg(Vector3 a, Vector3 b, string axis, bool foldTo90 = true)
        {
            Vector3 delta = b - a;
            if (delta.LengthSquared() < 1e-10f) return 0f;
            Vector3 dir = Vector3.Normalize(delta);

            Vector3 reference;
            if (axis == "horizontal") reference = Vector3.UnitX;
            else if (axis == "forward") reference = Vector3.UnitZ;
            else reference = Vector3.UnitY;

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

        public static CalibratedBones ClampProportions(CalibratedBones raw)
        {
            return new CalibratedBones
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
        }

        /// <summary>Averages bone lengths across a 5-second standing calibration window and clamps to human range.</summary>
        public static CalibratedBones CalibrateStanding(IReadOnlyList<PoseFrame> samples)
        {
            if (samples == null || samples.Count == 0)
            {
                return new CalibratedBones();
            }

            CalibratedBones acc = new CalibratedBones();
            int valid = 0;

            for (int i = 0; i < samples.Count; i++)
            {
                PoseFrame f = samples[i];
                if (!f.IsValid) continue;

                Vector3 hipMid = Midpoint(f[CoreJoint.LeftHip].Position, f[CoreJoint.RightHip].Position);
                Vector3 shMid = Midpoint(f[CoreJoint.LeftShoulder].Position, f[CoreJoint.RightShoulder].Position);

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
        /// Forward-kinematics Personal Ghost builder ("You, Done Right").
        /// Rebuilds the reference pose on the user's calibrated bone lengths and aligns
        /// its hip midpoint directly to liveHipMid so separation equals the exact correction.
        /// </summary>
        public static Vector3[] BuildPersonalGhost(
            string pose,
            CalibratedBones bones,
            PoseSide side,
            Vector3 liveHipMid,
            float squatDepth01 = 1f)
        {
            Vector3[] g = new Vector3[PoseFrame.CoreJointCount];
            float halfHip = bones.HipWidth * 0.5f;
            float halfSh = bones.ShoulderWidth * 0.5f;

            void Set(CoreJoint joint, Vector3 value)
            {
                g[(int)joint] = value;
            }

            if (pose == "squat")
            {
                float d = Math.Clamp(squatDepth01, 0f, 1f);
                float tRad = (2f + 20f * d) * DegToRad;
                float hRad = (62f * d) * DegToRad;
                float sRad = (16f * d) * DegToRad;
                float armRad = (12f + 70f * d) * DegToRad;
                float stanceHalf = halfHip + 0.05f;
                float kneeOut = (stanceHalf - halfHip + 0.04f) * d;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, 0f, 0f));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, 0f, 0f));

                Vector3 shMid = new Vector3(0f, MathF.Cos(tRad) * bones.TorsoLength, MathF.Sin(tRad) * bones.TorsoLength);
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, shMid.Y, shMid.Z));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, shMid.Y, shMid.Z));
                Set(CoreJoint.Nose, new Vector3(0f, shMid.Y + MathF.Cos(tRad * 0.5f) * bones.HeadOffset, shMid.Z + MathF.Sin(tRad * 0.5f) * bones.HeadOffset + 0.02f));

                for (int i = 0; i < 2; i++)
                {
                    bool isLeft = i == 0;
                    float sign = isLeft ? 1f : -1f;
                    CoreJoint shJ = isLeft ? CoreJoint.LeftShoulder : CoreJoint.RightShoulder;
                    CoreJoint elJ = isLeft ? CoreJoint.LeftElbow : CoreJoint.RightElbow;
                    CoreJoint wrJ = isLeft ? CoreJoint.LeftWrist : CoreJoint.RightWrist;
                    CoreJoint hpJ = isLeft ? CoreJoint.LeftHip : CoreJoint.RightHip;
                    CoreJoint knJ = isLeft ? CoreJoint.LeftKnee : CoreJoint.RightKnee;
                    CoreJoint anJ = isLeft ? CoreJoint.LeftAnkle : CoreJoint.RightAnkle;
                    CoreJoint hlJ = isLeft ? CoreJoint.LeftHeel : CoreJoint.RightHeel;
                    CoreJoint fiJ = isLeft ? CoreJoint.LeftFootIndex : CoreJoint.RightFootIndex;

                    Vector3 sh = g[(int)shJ];
                    Vector3 elbow = new Vector3(sh.X + sign * 0.04f, sh.Y - MathF.Cos(armRad) * bones.UpperArm, sh.Z + MathF.Sin(armRad) * bones.UpperArm);
                    Vector3 wrist = new Vector3(elbow.X, elbow.Y - MathF.Cos(armRad + 0.06f) * bones.Forearm, elbow.Z + MathF.Sin(armRad + 0.06f) * bones.Forearm);
                    Set(elJ, elbow);
                    Set(wrJ, wrist);

                    Vector3 hip = g[(int)hpJ];
                    Vector3 knee = new Vector3(hip.X + sign * kneeOut, hip.Y - MathF.Cos(hRad) * bones.Thigh, hip.Z + MathF.Sin(hRad) * bones.Thigh);
                    Vector3 ankle = new Vector3(sign * stanceHalf, knee.Y - MathF.Cos(sRad) * bones.Shin, knee.Z - MathF.Sin(sRad) * bones.Shin);
                    Set(knJ, knee);
                    Set(anJ, ankle);
                    Set(hlJ, new Vector3(ankle.X, ankle.Y - 0.03f, ankle.Z - 0.05f));
                    Set(fiJ, new Vector3(ankle.X + sign * 0.03f, ankle.Y - 0.04f, ankle.Z + bones.Foot * 0.85f));
                }
            }
            else if (pose == "warrior2")
            {
                float dir = side == PoseSide.Left ? 1f : -1f;
                bool frontLeft = side == PoseSide.Left;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, 0f, 0f));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, 0f, 0f));
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, bones.TorsoLength, 0f));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, bones.TorsoLength, 0f));
                Set(CoreJoint.Nose, new Vector3(dir * 0.04f, bones.TorsoLength + bones.HeadOffset, 0.04f));

                Set(CoreJoint.LeftElbow, new Vector3(halfSh + bones.UpperArm, bones.TorsoLength, 0f));
                Set(CoreJoint.LeftWrist, new Vector3(halfSh + bones.UpperArm + bones.Forearm, bones.TorsoLength, 0f));
                Set(CoreJoint.RightElbow, new Vector3(-halfSh - bones.UpperArm, bones.TorsoLength, 0f));
                Set(CoreJoint.RightWrist, new Vector3(-halfSh - bones.UpperArm - bones.Forearm, bones.TorsoLength, 0f));

                CoreJoint fHip = frontLeft ? CoreJoint.LeftHip : CoreJoint.RightHip;
                CoreJoint fKnee = frontLeft ? CoreJoint.LeftKnee : CoreJoint.RightKnee;
                CoreJoint fAnkle = frontLeft ? CoreJoint.LeftAnkle : CoreJoint.RightAnkle;
                CoreJoint fHeel = frontLeft ? CoreJoint.LeftHeel : CoreJoint.RightHeel;
                CoreJoint fFoot = frontLeft ? CoreJoint.LeftFootIndex : CoreJoint.RightFootIndex;

                CoreJoint bHip = frontLeft ? CoreJoint.RightHip : CoreJoint.LeftHip;
                CoreJoint bKnee = frontLeft ? CoreJoint.RightKnee : CoreJoint.LeftKnee;
                CoreJoint bAnkle = frontLeft ? CoreJoint.RightAnkle : CoreJoint.LeftAnkle;
                CoreJoint bHeel = frontLeft ? CoreJoint.RightHeel : CoreJoint.LeftHeel;
                CoreJoint bFoot = frontLeft ? CoreJoint.RightFootIndex : CoreJoint.LeftFootIndex;

                Vector3 fh = g[(int)fHip];
                Vector3 fk = new Vector3(fh.X + dir * bones.Thigh * 0.96f, fh.Y - bones.Thigh * 0.24f, 0.04f);
                Vector3 fa = new Vector3(fk.X, fk.Y - bones.Shin * 0.98f, 0.04f);
                Set(fKnee, fk);
                Set(fAnkle, fa);
                Set(fHeel, new Vector3(fa.X - dir * 0.04f, fa.Y - 0.03f, fa.Z));
                Set(fFoot, new Vector3(fa.X + dir * bones.Foot * 0.85f, fa.Y - 0.04f, fa.Z));

                float backRad = 36f * DegToRad;
                Vector3 bh = g[(int)bHip];
                Vector3 bk = new Vector3(bh.X - dir * MathF.Sin(backRad) * bones.Thigh, bh.Y - MathF.Cos(backRad) * bones.Thigh, 0f);
                Vector3 ba = new Vector3(bk.X - dir * MathF.Sin(backRad) * bones.Shin, bk.Y - MathF.Cos(backRad) * bones.Shin, 0f);
                Set(bKnee, bk);
                Set(bAnkle, ba);
                Set(bHeel, new Vector3(ba.X + dir * 0.04f, ba.Y - 0.03f, ba.Z - 0.04f));
                Set(bFoot, new Vector3(ba.X - dir * 0.03f, ba.Y - 0.04f, ba.Z + bones.Foot * 0.72f));
            }
            else
            {
                // Tree Pose: level pelvis, vertical standing leg, raised knee turned out ~78 deg
                float dir = side == PoseSide.Left ? 1f : -1f;
                bool raisedLeft = side == PoseSide.Left;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, 0f, 0f));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, 0f, 0f));
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, bones.TorsoLength, 0f));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, bones.TorsoLength, 0f));
                Set(CoreJoint.Nose, new Vector3(0f, bones.TorsoLength + bones.HeadOffset, 0.03f));

                Set(CoreJoint.LeftElbow, new Vector3(halfSh + 0.08f, bones.TorsoLength - bones.UpperArm * 0.85f, 0.14f));
                Set(CoreJoint.LeftWrist, new Vector3(0.03f, bones.TorsoLength - bones.UpperArm * 0.45f, 0.28f));
                Set(CoreJoint.RightElbow, new Vector3(-halfSh - 0.08f, bones.TorsoLength - bones.UpperArm * 0.85f, 0.14f));
                Set(CoreJoint.RightWrist, new Vector3(-0.03f, bones.TorsoLength - bones.UpperArm * 0.45f, 0.28f));

                CoreJoint sHip = raisedLeft ? CoreJoint.RightHip : CoreJoint.LeftHip;
                CoreJoint sKnee = raisedLeft ? CoreJoint.RightKnee : CoreJoint.LeftKnee;
                CoreJoint sAnkle = raisedLeft ? CoreJoint.RightAnkle : CoreJoint.LeftAnkle;
                CoreJoint sHeel = raisedLeft ? CoreJoint.RightHeel : CoreJoint.LeftHeel;
                CoreJoint sFoot = raisedLeft ? CoreJoint.RightFootIndex : CoreJoint.LeftFootIndex;

                CoreJoint rHip = raisedLeft ? CoreJoint.LeftHip : CoreJoint.RightHip;
                CoreJoint rKnee = raisedLeft ? CoreJoint.LeftKnee : CoreJoint.RightKnee;
                CoreJoint rAnkle = raisedLeft ? CoreJoint.LeftAnkle : CoreJoint.RightAnkle;
                CoreJoint rHeel = raisedLeft ? CoreJoint.LeftHeel : CoreJoint.RightHeel;
                CoreJoint rFoot = raisedLeft ? CoreJoint.LeftFootIndex : CoreJoint.RightFootIndex;

                Vector3 sh = g[(int)sHip];
                Vector3 sk = new Vector3(sh.X, sh.Y - bones.Thigh, 0f);
                Vector3 sa = new Vector3(sk.X, sk.Y - bones.Shin, 0f);
                Set(sKnee, sk);
                Set(sAnkle, sa);
                Set(sHeel, new Vector3(sa.X, sa.Y - 0.03f, sa.Z - 0.05f));
                Set(sFoot, new Vector3(sa.X, sa.Y - 0.04f, sa.Z + bones.Foot * 0.85f));

                float turnoutRad = 78f * DegToRad;
                Vector3 rh = g[(int)rHip];
                Vector3 rk = new Vector3(rh.X + dir * MathF.Sin(turnoutRad) * bones.Thigh * 0.90f, rh.Y - 0.22f * bones.Thigh, MathF.Cos(turnoutRad) * bones.Thigh * 0.90f);
                Vector3 ra = new Vector3(sh.X + dir * 0.05f, rh.Y - bones.Thigh * 0.72f, 0.02f);
                Set(rKnee, rk);
                Set(rAnkle, ra);
                Set(rHeel, new Vector3(ra.X, ra.Y + 0.02f, ra.Z));
                Set(rFoot, new Vector3(ra.X + dir * 0.03f, ra.Y - 0.10f, ra.Z + 0.03f));
            }

            Vector3 ghostHipMid = Midpoint(g[(int)CoreJoint.LeftHip], g[(int)CoreJoint.RightHip]);
            Vector3 offset = liveHipMid - ghostHipMid;
            for (int i = 0; i < g.Length; i++)
            {
                g[i] += offset;
            }

            return g;
        }
    }
}
