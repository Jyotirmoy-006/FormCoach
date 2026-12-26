using System;
using System.IO;
using System.Numerics;
using Newtonsoft.Json;

namespace FormCoach.PoseEngine
{
    public interface IPoseInputSource
    {
        string SourceName { get; }
        bool IsSimulated { get; }
        bool TryReadFrame(out PoseFrame? frame);
        void Reset();
    }

    /// <summary>Reads Recorded Clip JSON files matching docs/CONTRACT.md schema v1.</summary>
    public sealed class RecordedClipPoseInputSource : IPoseInputSource
    {
        private readonly RecordedClipDto _clip;
        private int _index;

        public string SourceName
        {
            get { return "RecordedClip:" + _clip.Pose + "/" + _clip.Label; }
        }

        public bool IsSimulated
        {
            get { return false; }
        }

        public int FrameCount
        {
            get { return _clip.Frames.Length; }
        }

        public RecordedClipPoseInputSource(string jsonPath)
            : this(JsonConvert.DeserializeObject<RecordedClipDto>(File.ReadAllText(jsonPath))
                ?? throw new InvalidDataException("Could not deserialize clip: " + jsonPath))
        {
        }

        public RecordedClipPoseInputSource(RecordedClipDto clip)
        {
            if (clip.Version != 1)
            {
                throw new InvalidDataException("Unsupported clip version: " + clip.Version);
            }
            _clip = clip;
        }

        public bool TryReadFrame(out PoseFrame? frame)
        {
            if (_clip.Frames.Length == 0)
            {
                frame = null;
                return false;
            }

            BridgeMessageDto msg = _clip.Frames[_index];
            _index = (_index + 1) % _clip.Frames.Length;
            frame = MediaPipeMapper.ToPoseFrame(msg);
            return frame.IsValid;
        }

        public void Reset()
        {
            _index = 0;
        }
    }

    public sealed class SimulatorSettings
    {
        public string Pose { get; set; } = "squat";
        public float SquatDepth { get; set; } = 0.85f;
        public float SquatTorsoLeanDeg { get; set; } = 16f;
        public float SquatKneeCaveDeg { get; set; }
        public PoseSide ActiveSide { get; set; } = PoseSide.Right;
        public float WarriorKneeDeg { get; set; } = 95f;
        public float TreeTurnoutDeg { get; set; } = 75f;
        public bool OccludeLeftKnee { get; set; }
    }

    /// <summary>Interactive Simulator source clearly marked as simulated input.</summary>
    public sealed class SimulatorPoseInputSource : IPoseInputSource
    {
        public string SourceName
        {
            get { return "Simulator (Simulated input)"; }
        }

        public bool IsSimulated
        {
            get { return true; }
        }

        public SimulatorSettings Settings { get; }

        private float _t;

        public SimulatorPoseInputSource(SimulatorSettings? settings = null)
        {
            Settings = settings ?? new SimulatorSettings();
        }

        public bool TryReadFrame(out PoseFrame? frame)
        {
            frame = BuildFrame(Settings, _t);
            _t += 1f / 30f;
            return true;
        }

        public void Reset()
        {
            _t = 0f;
        }

        public static PoseFrame BuildStanding(CalibratedBones bones, float t)
        {
            float halfHip = bones.HipWidth * 0.5f;
            float halfSh = bones.ShoulderWidth * 0.5f;
            float hipY = bones.Shin + bones.Thigh + 0.06f;
            float shY = hipY + bones.TorsoLength;

            JointSample[] j = new JointSample[PoseFrame.CoreJointCount];
            void Set(CoreJoint k, Vector3 p, float c = 0.98f)
            {
                j[(int)k] = new JointSample(p, c);
            }

            Set(CoreJoint.Nose, new Vector3(0f, shY + bones.HeadOffset, 0.03f));
            Set(CoreJoint.LeftShoulder, new Vector3(halfSh, shY, 0f));
            Set(CoreJoint.RightShoulder, new Vector3(-halfSh, shY, 0f));
            Set(CoreJoint.LeftElbow, new Vector3(halfSh + 0.05f, shY - bones.UpperArm, 0.02f));
            Set(CoreJoint.RightElbow, new Vector3(-halfSh - 0.05f, shY - bones.UpperArm, 0.02f));
            Set(CoreJoint.LeftWrist, new Vector3(halfSh + 0.07f, shY - bones.UpperArm - bones.Forearm, 0.04f));
            Set(CoreJoint.RightWrist, new Vector3(-halfSh - 0.07f, shY - bones.UpperArm - bones.Forearm, 0.04f));
            Set(CoreJoint.LeftHip, new Vector3(halfHip, hipY, 0f));
            Set(CoreJoint.RightHip, new Vector3(-halfHip, hipY, 0f));
            Set(CoreJoint.LeftKnee, new Vector3(halfHip, bones.Shin + 0.06f, 0f));
            Set(CoreJoint.RightKnee, new Vector3(-halfHip, bones.Shin + 0.06f, 0f));
            Set(CoreJoint.LeftAnkle, new Vector3(halfHip, 0.06f, 0f));
            Set(CoreJoint.RightAnkle, new Vector3(-halfHip, 0.06f, 0f));
            Set(CoreJoint.LeftHeel, new Vector3(halfHip, 0.03f, -0.05f));
            Set(CoreJoint.RightHeel, new Vector3(-halfHip, 0.03f, -0.05f));
            Set(CoreJoint.LeftFootIndex, new Vector3(halfHip + 0.02f, 0.02f, bones.Foot * 0.85f));
            Set(CoreJoint.RightFootIndex, new Vector3(-halfHip - 0.02f, 0.02f, bones.Foot * 0.85f));

            return new PoseFrame(t, true, j);
        }

        public static PoseFrame BuildFrame(SimulatorSettings s, float t)
        {
            CalibratedBones b = new CalibratedBones();
            float halfHip = b.HipWidth * 0.5f;
            float halfSh = b.ShoulderWidth * 0.5f;
            JointSample[] j = new JointSample[PoseFrame.CoreJointCount];
            void Set(CoreJoint k, Vector3 p, float c = 0.98f)
            {
                if (s.OccludeLeftKnee && k == CoreJoint.LeftKnee) c = 0.25f;
                j[(int)k] = new JointSample(p, c);
            }

            if (s.Pose == "warrior2")
            {
                int dir = s.ActiveSide == PoseSide.Left ? 1 : -1;
                CoreJoint fKnee = dir == 1 ? CoreJoint.LeftKnee : CoreJoint.RightKnee;
                CoreJoint fAnkle = dir == 1 ? CoreJoint.LeftAnkle : CoreJoint.RightAnkle;
                CoreJoint bKnee = dir == 1 ? CoreJoint.RightKnee : CoreJoint.LeftKnee;
                CoreJoint bAnkle = dir == 1 ? CoreJoint.RightAnkle : CoreJoint.LeftAnkle;

                float flexRad = Math.Clamp(180f - s.WarriorKneeDeg, 10f, 88f) * PoseMath.DegToRad;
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

                Set(fKnee, new Vector3(kneeX, kneeY, 0.04f));
                Set(fAnkle, new Vector3(kneeX, 0.06f, 0.04f));
                Set(bKnee, new Vector3(-dir * 0.40f, (hipY + 0.06f) * 0.5f, 0f));
                Set(bAnkle, new Vector3(-dir * 0.65f, 0.06f, 0f));
                Set(CoreJoint.LeftHeel, j[(int)CoreJoint.LeftAnkle].Position - new Vector3(0f, 0.03f, 0.04f));
                Set(CoreJoint.RightHeel, j[(int)CoreJoint.RightAnkle].Position - new Vector3(0f, 0.03f, 0.04f));
                Set(CoreJoint.LeftFootIndex, j[(int)CoreJoint.LeftAnkle].Position + new Vector3(0f, -0.04f, 0.12f));
                Set(CoreJoint.RightFootIndex, j[(int)CoreJoint.RightAnkle].Position + new Vector3(0f, -0.04f, 0.12f));
            }
            else if (s.Pose == "tree")
            {
                int dir = s.ActiveSide == PoseSide.Left ? 1 : -1;
                float hipY = 0.06f + b.Shin + b.Thigh;
                float shY = hipY + b.TorsoLength;
                float rad = s.TreeTurnoutDeg * PoseMath.DegToRad;

                Set(CoreJoint.LeftHip, new Vector3(halfHip, hipY, 0f));
                Set(CoreJoint.RightHip, new Vector3(-halfHip, hipY, 0f));
                Set(CoreJoint.LeftShoulder, new Vector3(halfSh, shY, 0f));
                Set(CoreJoint.RightShoulder, new Vector3(-halfSh, shY, 0f));
                Set(CoreJoint.Nose, new Vector3(0f, shY + b.HeadOffset, 0.03f));
                Set(CoreJoint.LeftElbow, new Vector3(halfSh, shY - b.UpperArm, 0.1f));
                Set(CoreJoint.RightElbow, new Vector3(-halfSh, shY - b.UpperArm, 0.1f));
                Set(CoreJoint.LeftWrist, new Vector3(0.03f, shY - b.UpperArm * 0.5f, 0.25f));
                Set(CoreJoint.RightWrist, new Vector3(-0.03f, shY - b.UpperArm * 0.5f, 0.25f));

                CoreJoint standingAnkle = dir == 1 ? CoreJoint.RightAnkle : CoreJoint.LeftAnkle;
                CoreJoint standingKnee = dir == 1 ? CoreJoint.RightKnee : CoreJoint.LeftKnee;
                CoreJoint raisedAnkle = dir == 1 ? CoreJoint.LeftAnkle : CoreJoint.RightAnkle;
                CoreJoint raisedKnee = dir == 1 ? CoreJoint.LeftKnee : CoreJoint.RightKnee;

                Set(standingKnee, new Vector3(-dir * halfHip, 0.06f + b.Shin, 0f));
                Set(standingAnkle, new Vector3(-dir * halfHip, 0.06f, 0f));
                Set(raisedKnee, new Vector3(dir * (halfHip + MathF.Sin(rad) * b.Thigh * 0.9f), hipY - 0.10f, MathF.Cos(rad) * b.Thigh * 0.9f));
                Set(raisedAnkle, new Vector3(-dir * 0.06f, hipY - b.Thigh * 0.72f, 0.02f));
                Set(CoreJoint.LeftHeel, j[(int)CoreJoint.LeftAnkle].Position);
                Set(CoreJoint.RightHeel, j[(int)CoreJoint.RightAnkle].Position);
                Set(CoreJoint.LeftFootIndex, j[(int)CoreJoint.LeftAnkle].Position + new Vector3(0f, -0.02f, 0.08f));
                Set(CoreJoint.RightFootIndex, j[(int)CoreJoint.RightAnkle].Position + new Vector3(0f, -0.02f, 0.08f));
            }
            else
            {
                float d = Math.Clamp(s.SquatDepth, 0f, 1f);
                float hRad = (2f + 66f * d) * PoseMath.DegToRad;
                float sRad = (18f * d) * PoseMath.DegToRad;
                float tRad = (3f + (15f + s.SquatTorsoLeanDeg) * d) * PoseMath.DegToRad;
                float stanceHalf = halfHip + 0.05f;
                float kneeCave = MathF.Tan(s.SquatKneeCaveDeg * PoseMath.DegToRad) * b.Thigh * 0.65f * d;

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
                Set(CoreJoint.LeftKnee, new Vector3(stanceHalf - kneeCave, kneeY, kneeZ));
                Set(CoreJoint.RightKnee, new Vector3(-stanceHalf + kneeCave, kneeY, kneeZ));
                Set(CoreJoint.LeftAnkle, new Vector3(stanceHalf, ankleY, 0f));
                Set(CoreJoint.RightAnkle, new Vector3(-stanceHalf, ankleY, 0f));
                Set(CoreJoint.LeftHeel, new Vector3(stanceHalf, 0.025f, -0.05f));
                Set(CoreJoint.RightHeel, new Vector3(-stanceHalf, 0.025f, -0.05f));
                Set(CoreJoint.LeftFootIndex, new Vector3(stanceHalf, 0.015f, 0.13f));
                Set(CoreJoint.RightFootIndex, new Vector3(-stanceHalf, 0.015f, 0.13f));
            }

            return new PoseFrame(t, true, j);
        }
    }
}
