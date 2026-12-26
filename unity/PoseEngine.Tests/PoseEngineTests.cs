using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FormCoach.PoseEngine;
using Xunit;

namespace FormCoach.PoseEngine.Tests
{
    public class PoseEngineTests
    {
        private static PoseRuleSet LoadRule(string fileName)
        {
            return RuleLoader.LoadFromFile(Path.Combine("..", "Assets", "FormCoach", "PoseEngine", "Rules", fileName));
        }

        [Fact]
        public void JointAngle_OrthogonalVectors_Returns90Degrees()
        {
            float deg = PoseMath.JointAngleDeg(Vector3.UnitY, Vector3.Zero, Vector3.UnitX);
            Assert.InRange(deg, 89.99f, 90.01f);
        }

        [Fact]
        public void AxisTilt_30DegreesFromVertical_MeasuresCorrectly()
        {
            float rad = 30f * PoseMath.DegToRad;
            float deg = PoseMath.AxisTiltDeg(Vector3.Zero, new Vector3(0f, MathF.Cos(rad), MathF.Sin(rad)), "vertical");
            Assert.InRange(deg, 29.9f, 30.1f);
        }

        [Fact]
        public void ColorThresholds_WithHoldTimeDebounce_PreventsFlicker()
        {
            PoseRuleSet rule = LoadRule("warrior2.json");
            PoseEngine engine = new PoseEngine(1.0f);

            PoseFrame good = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 95f }, 0.0f);
            PoseFrame bad = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 148f }, 0.06f);
            PoseFrame badHeld = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 148f }, 0.30f);

            JointEvaluation r1 = engine.Evaluate(good, rule, true).Evaluations.First(e => e.CheckId == "warrior2_front_knee");
            JointEvaluation r2 = engine.Evaluate(bad, rule, true).Evaluations.First(e => e.CheckId == "warrior2_front_knee");
            JointEvaluation r3 = engine.Evaluate(badHeld, rule, true).Evaluations.First(e => e.CheckId == "warrior2_front_knee");

            Assert.Equal(JointStatus.Green, r1.Status);
            Assert.Equal(JointStatus.Green, r2.Status);
            Assert.Equal(JointStatus.Red, r3.Status);
        }

        [Fact]
        public void LowConfidenceJoint_IsFilteredAndEmitsNeedVisibilityEvent()
        {
            PoseRuleSet rule = LoadRule("squat.json");
            PoseEngine engine = new PoseEngine(1.0f);

            PoseFrame frame = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings
            {
                Pose = "squat",
                SquatDepth = 0.45f,
                OccludeLeftKnee = true
            }, 0.5f);

            PoseEvaluation res = engine.Evaluate(frame, rule, true);
            JointEvaluation depth = res.Evaluations.First(e => e.CheckId == "squat_knee_depth");

            Assert.Equal(JointStatus.LowConfidence, depth.Status);
            Assert.Equal(JointStatus.LowConfidence, res.JointStatuses[(int)CoreJoint.LeftKnee]);
            Assert.Contains(res.Events, e => e.Type == PoseEventType.NeedVisibility && e.Joint == CoreJoint.LeftKnee);
        }

        [Fact]
        public void CheckFixedEvent_FiresWhenJointReturnsToGreen()
        {
            PoseRuleSet rule = LoadRule("warrior2.json");
            PoseEngine engine = new PoseEngine(1.0f);

            PoseFrame bad1 = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 148f }, 0.0f);
            PoseFrame good1 = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 95f }, 0.05f);
            PoseFrame goodHeld = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 95f }, 0.30f);

            engine.Evaluate(bad1, rule, true);
            engine.Evaluate(good1, rule, true);
            PoseEvaluation fixedEval = engine.Evaluate(goodHeld, rule, true);

            Assert.Contains(fixedEval.Events, e => e.Type == PoseEventType.CheckFixed && e.CheckId == "warrior2_front_knee");
        }

        [Fact]
        public void BoneCalibration_AveragesAndClampsHumanProportions()
        {
            CalibratedBones clamped = PoseMath.ClampProportions(new CalibratedBones { Thigh = 2.1f, Shin = 0.05f });
            Assert.Equal(0.58f, clamped.Thigh);
            Assert.Equal(0.28f, clamped.Shin);

            PoseFrame[] samples = new PoseFrame[]
            {
                SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), 0.0f),
                SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), 1.0f),
                SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), 2.0f)
            };
            CalibratedBones avg = PoseMath.CalibrateStanding(samples);

            Assert.True(avg.IsCalibrated);
            Assert.Equal(3, avg.SampleCount);
        }

        [Fact]
        public void GhostPose_UsesCalibratedBonesAndAlignsToLiveHips()
        {
            PoseRuleSet rule = LoadRule("squat.json");
            PoseEngine engine = new PoseEngine(1.0f);
            CalibratedBones custom = new CalibratedBones { TorsoLength = 0.60f, Thigh = 0.50f, IsCalibrated = true };
            engine.SetCalibratedBones(custom);

            PoseFrame frame = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "squat", SquatDepth = 0.8f }, 0.2f);
            PoseEvaluation res = engine.Evaluate(frame, rule, true);

            Assert.Equal(PoseFrame.CoreJointCount, res.GhostPose.Length);
            Vector3 liveHipMid = PoseMath.Midpoint(frame[CoreJoint.LeftHip].Position, frame[CoreJoint.RightHip].Position);
            Vector3 ghostHipMid = PoseMath.Midpoint(res.GhostPose[(int)CoreJoint.LeftHip], res.GhostPose[(int)CoreJoint.RightHip]);
            Assert.InRange(Vector3.Distance(liveHipMid, ghostHipMid), 0f, 0.001f);

            Vector3 ghostShMid = PoseMath.Midpoint(res.GhostPose[(int)CoreJoint.LeftShoulder], res.GhostPose[(int)CoreJoint.RightShoulder]);
            Assert.InRange(Vector3.Distance(ghostHipMid, ghostShMid), 0.59f, 0.61f);
        }

        [Fact]
        public void SquatRepMachine_CountsFullCycleAndEmitsRepCompletedEvent()
        {
            PoseRuleSet rule = LoadRule("squat.json");
            PoseEngine engine = new PoseEngine(1.0f);
            float[] depths = new float[] { 0f, 0.35f, 0.72f, 0.96f, 0.90f, 0.62f, 0.25f, 0f };
            bool sawBottom = false;
            bool sawRepEvent = false;
            int reps = 0;

            for (int i = 0; i < depths.Length; i++)
            {
                PoseFrame f = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings
                {
                    Pose = "squat",
                    SquatDepth = depths[i],
                    SquatTorsoLeanDeg = 8f
                }, i * 0.4f);

                PoseEvaluation r = engine.Evaluate(f, rule, true);
                if (r.SquatPhase == SquatPhase.Bottom) sawBottom = true;
                if (r.Events.Any(e => e.Type == PoseEventType.RepCompleted)) sawRepEvent = true;
                reps = r.RepCount;
            }

            Assert.True(sawBottom);
            Assert.True(sawRepEvent);
            Assert.Equal(1, reps);
        }

        [Fact]
        public void YogaAutoSideDetection_DetectsLeftAndRightLegs()
        {
            PoseEngine engine = new PoseEngine(1.0f);

            PoseFrame wLeft = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", ActiveSide = PoseSide.Left }, 0f);
            PoseFrame wRight = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", ActiveSide = PoseSide.Right }, 0f);
            PoseFrame tLeft = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "tree", ActiveSide = PoseSide.Left }, 0f);
            PoseFrame tRight = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "tree", ActiveSide = PoseSide.Right }, 0f);

            Assert.Equal(PoseSide.Left, engine.DetectActiveSide(wLeft, "warrior2"));
            Assert.Equal(PoseSide.Right, engine.DetectActiveSide(wRight, "warrior2"));
            Assert.Equal(PoseSide.Left, engine.DetectActiveSide(tLeft, "tree"));
            Assert.Equal(PoseSide.Right, engine.DetectActiveSide(tRight, "tree"));
        }
    }
}
