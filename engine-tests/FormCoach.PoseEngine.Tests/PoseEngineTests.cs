using System.IO;
using System.Linq;
using System.Numerics;
using FormCoach.PoseEngine;
using Xunit;

namespace FormCoach.PoseEngine.Tests;

public class PoseEngineTests
{
    private static PoseRuleSet LoadRule(string fileName) =>
        RuleLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Rules", fileName));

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
        float deg = PoseMath.AxisTiltDeg(Vector3.Zero, new Vector3(0, MathF.Cos(rad), MathF.Sin(rad)), "vertical");
        Assert.InRange(deg, 29.9f, 30.1f);
    }

    [Fact]
    public void ColorThresholds_WithHoldTimeDebounce_PreventsFlicker()
    {
        var rule = LoadRule("warrior2.json");
        var engine = new PoseEngine(1.0f);

        var good = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 95f }, 0.0f);
        var bad = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 148f }, 0.06f);
        var badHeld = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", WarriorKneeDeg = 148f }, 0.30f);

        var r1 = engine.Evaluate(good, rule, true).Evaluations.First(e => e.CheckId == "warrior2_front_knee");
        var r2 = engine.Evaluate(bad, rule, true).Evaluations.First(e => e.CheckId == "warrior2_front_knee");
        var r3 = engine.Evaluate(badHeld, rule, true).Evaluations.First(e => e.CheckId == "warrior2_front_knee");

        Assert.Equal(JointStatus.Green, r1.Status);
        Assert.Equal(JointStatus.Green, r2.Status); // still inside hold window
        Assert.Equal(JointStatus.Red, r3.Status);   // flipped after sustained hold
    }

    [Fact]
    public void LowConfidenceJoint_IsFilteredAndIgnoredFromScoring()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);

        var frame = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings
        {
            Pose = "squat",
            SquatDepth = 0.45f,
            OccludeLeftKnee = true
        }, 0.5f);

        var res = engine.Evaluate(frame, rule, true);
        var depth = res.Evaluations.First(e => e.CheckId == "squat_knee_depth");

        Assert.Equal(JointStatus.LowConfidence, depth.Status);
        Assert.Equal(JointStatus.LowConfidence, res.JointStatuses[(int)CoreJoint.LeftKnee]);
    }

    [Fact]
    public void BoneCalibration_AveragesAndClampsHumanProportions()
    {
        var clamped = PoseMath.ClampProportions(new CalibratedBones { Thigh = 2.1f, Shin = 0.05f });
        Assert.Equal(0.58f, clamped.Thigh);
        Assert.Equal(0.28f, clamped.Shin);

        var samples = new[]
        {
            SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), 0.0f),
            SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), 1.0f),
            SimulatorPoseInputSource.BuildStanding(new CalibratedBones(), 2.0f)
        };
        var avg = PoseMath.CalibrateStanding(samples);

        Assert.True(avg.IsCalibrated);
        Assert.Equal(3, avg.SampleCount);
    }

    [Fact]
    public void SquatRepMachine_CountsFullCycleCorrectly()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);
        float[] depths = { 0f, 0.35f, 0.72f, 0.96f, 0.90f, 0.62f, 0.25f, 0f };
        bool sawBottom = false;
        int reps = 0;

        for (int i = 0; i < depths.Length; i++)
        {
            var f = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings
            {
                Pose = "squat",
                SquatDepth = depths[i],
                SquatTorsoLeanDeg = 8f
            }, i * 0.4f);

            var r = engine.Evaluate(f, rule, true);
            if (r.SquatPhase == SquatPhase.Bottom) sawBottom = true;
            reps = r.RepCount;
        }

        Assert.True(sawBottom);
        Assert.Equal(1, reps);
    }

    [Fact]
    public void YogaAutoSideDetection_DetectsLeftAndRightLegs()
    {
        var engine = new PoseEngine(1.0f);

        var wLeft = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", ActiveSide = PoseSide.Left }, 0f);
        var wRight = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "warrior2", ActiveSide = PoseSide.Right }, 0f);
        var tLeft = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "tree", ActiveSide = PoseSide.Left }, 0f);
        var tRight = SimulatorPoseInputSource.BuildFrame(new SimulatorSettings { Pose = "tree", ActiveSide = PoseSide.Right }, 0f);

        Assert.Equal(PoseSide.Left, engine.DetectActiveSide(wLeft, "warrior2"));
        Assert.Equal(PoseSide.Right, engine.DetectActiveSide(wRight, "warrior2"));
        Assert.Equal(PoseSide.Left, engine.DetectActiveSide(tLeft, "tree"));
        Assert.Equal(PoseSide.Right, engine.DetectActiveSide(tRight, "tree"));
    }

    private static PoseFrame Squat(float depth, float t, float torsoLeanDeg = 16f) =>
        SimulatorPoseInputSource.BuildFrame(new SimulatorSettings
        {
            Pose = "squat",
            SquatDepth = depth,
            SquatTorsoLeanDeg = torsoLeanDeg
        }, t);

    [Fact]
    public void SquatDepth_IsNeutralUntilBottom_ThenJudged()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);

        engine.Evaluate(Squat(0f, 0f), rule, true);                        // standing
        var goingDown = engine.Evaluate(Squat(0.45f, 0.3f), rule, true);   // shallow, still descending

        Assert.Equal(SquatPhase.GoingDown, goingDown.SquatPhase);
        var depthDown = goingDown.Evaluations.First(e => e.CheckId == "squat_knee_depth");
        Assert.Equal(JointStatus.Green, depthDown.Status);                 // must not flash red mid-descent
        Assert.Null(depthDown.Tip);

        var bottom = engine.Evaluate(Squat(0.96f, 0.6f), rule, true);      // good depth at Bottom
        Assert.Equal(SquatPhase.Bottom, bottom.SquatPhase);
        Assert.Equal(JointStatus.Green, bottom.Evaluations.First(e => e.CheckId == "squat_knee_depth").Status);
    }

    [Fact]
    public void SquatDepth_ShallowBottom_IsRed()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);

        engine.Evaluate(Squat(0f, 0f), rule, true);
        engine.Evaluate(Squat(0.6f, 0.3f), rule, true);              // -> GoingDown
        engine.Evaluate(Squat(0.6f, 0.6f), rule, true);              // -> Bottom, debounce pending
        var judged = engine.Evaluate(Squat(0.6f, 0.9f), rule, true); // debounce commits

        Assert.Equal(SquatPhase.Bottom, judged.SquatPhase);
        Assert.Equal(JointStatus.Red, judged.Evaluations.First(e => e.CheckId == "squat_knee_depth").Status);
    }

    [Fact]
    public void SquatDepth_CheckFixed_FiresWhenRisingFromShallowBottom()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);

        engine.Evaluate(Squat(0f, 0f), rule, true);
        engine.Evaluate(Squat(0.6f, 0.3f), rule, true);
        engine.Evaluate(Squat(0.6f, 0.6f), rule, true);
        var red = engine.Evaluate(Squat(0.6f, 0.9f), rule, true);
        Assert.Equal(JointStatus.Red, red.Evaluations.First(e => e.CheckId == "squat_knee_depth").Status);

        var rising = engine.Evaluate(Squat(0.3f, 1.2f), rule, true); // leaves Bottom -> neutral again
        Assert.Contains(rising.Events, e => e.Kind == PoseEventKind.CheckFixed && e.CheckId == "squat_knee_depth");
    }

    [Fact]
    public void SquatRepEvents_RepCompleted_FiresOnStandingUp()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);
        float[] depths = { 0f, 0.35f, 0.72f, 0.96f, 0.90f, 0.62f, 0.25f, 0f };

        bool sawRepEvent = false;
        PoseEvaluation? last = null;
        for (int i = 0; i < depths.Length; i++)
        {
            last = engine.Evaluate(Squat(depths[i], i * 0.4f), rule, true);
            if (last.Events.Any(e => e.Kind == PoseEventKind.RepCompleted)) sawRepEvent = true;
        }

        Assert.True(sawRepEvent);
        Assert.Equal(1, last!.RepCount);
    }

    [Fact]
    public void WorstMoment_RetainsSessionWorst_AcrossReps()
    {
        var rule = LoadRule("squat.json");
        var engine = new PoseEngine(1.0f);

        // Rep 1: shallow bottom (red depth) -> low score, becomes the session worst.
        float[] bad = { 0f, 0.30f, 0.55f, 0.62f, 0.62f, 0.30f, 0f };
        PoseEvaluation? last = null;
        for (int i = 0; i < bad.Length; i++)
            last = engine.Evaluate(Squat(bad[i], i * 0.25f), rule, true);

        Assert.NotNull(last!.WorstMoment);
        int badScore = last.WorstMoment!.Score;
        Assert.True(badScore < 90, $"expected a low worst score, got {badScore}");

        // Rep 2: good depth -> higher score; session worst must NOT be overwritten.
        float[] good = { 0f, 0.35f, 0.72f, 0.96f, 0.96f, 0.80f, 0.40f, 0f };
        float t0 = bad.Length * 0.25f;
        for (int i = 0; i < good.Length; i++)
            last = engine.Evaluate(Squat(good[i], t0 + i * 0.25f), rule, true);

        Assert.NotNull(last.WorstMoment);
        Assert.Equal(badScore, last.WorstMoment!.Score);
        Assert.Equal(1, last.WorstMoment.RepNumber);
    }

    [Fact]
    public void GhostPose_HipMidpointAlignsToLiveHips()
    {
        var frame = Squat(0.8f, 0f, 20f);
        var ghost = PoseMath.BuildPersonalGhost(frame, "squat", PoseSide.None, new CalibratedBones(), 0.94f);

        Vector3 liveHip = (frame[CoreJoint.LeftHip].Position + frame[CoreJoint.RightHip].Position) * 0.5f;
        Vector3 ghostHip = (ghost[(int)CoreJoint.LeftHip] + ghost[(int)CoreJoint.RightHip]) * 0.5f;

        Assert.True(Vector3.Distance(liveHip, ghostHip) < 1e-3f);
    }
}
