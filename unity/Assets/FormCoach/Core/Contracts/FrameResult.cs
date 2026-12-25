// FormCoach shared contract v1 (see docs/CONTRACT.md). Engine output consumed by the app.
using System;
using System.Collections.Generic;

namespace FormCoach.Core
{
    public enum JointStatus
    {
        NotJudged = 0,   // no check uses this joint right now
        Good = 1,        // green
        Warn = 2,        // yellow (outside target, inside margin)
        Bad = 3,         // red
        NotVisible = 4,  // grey: confidence too low, deliberately not judged
    }

    /// <summary>Which way the user should move to get back into range.</summary>
    public enum FixDirection { None = 0, Increase = 1, Decrease = 2 }

    public enum RepPhase { None = 0, Standing = 1, Descending = 2, Bottom = 3, Ascending = 4 }

    public enum EngineEventType
    {
        RepCompleted = 0,
        HoldStarted = 1,     // static pose entered and stable
        HoldBroken = 2,
        TipChanged = 3,
        CheckFixed = 4,      // a check went from Warn/Bad to Good (app plays "good" sound)
        NeedVisibility = 5,  // engine needs the user to reposition (text in EngineEvent.message)
        CalibrationDone = 6,
    }

    /// <summary>State of one rule check this frame. Enough data for the app to draw an angle arc.</summary>
    [Serializable]
    public sealed class CheckResult
    {
        public string id;              // matches rule file check id, e.g. "front_knee"
        public JointStatus status;
        /// <summary>Joint where the arc/arrow is drawn (vertex of the angle).</summary>
        public Joint anchor;
        /// <summary>The three joints defining the angle (a-anchor-b), or a,anchor for direction checks.</summary>
        public Joint a, b;
        public float valueDeg;         // current measured angle
        public float targetMinDeg, targetMaxDeg;
        public float marginDeg;        // yellow band width
        public FixDirection fix;
        /// <summary>Importance 0..1 used to pick the single active tip (engine decides; app may display).</summary>
        public float priority;
        public string tip;             // tip text for the current violation, null when Good
    }

    [Serializable]
    public sealed class ActiveTip
    {
        public string checkId;
        public Joint anchor;
        public string text;            // short, speakable ("Bend your front knee more")
        public FixDirection fix;
    }

    [Serializable]
    public sealed class EngineEvent
    {
        public EngineEventType type;
        public double time;
        public string checkId;         // optional
        public string message;         // optional, speakable
    }

    /// <summary>Per-user bone lengths from calibration (metres). Used for the Personal Ghost.</summary>
    [Serializable]
    public sealed class BodyCalibration
    {
        public bool done;
        public float upperArm, forearm, thigh, shin, shoulderWidth, hipWidth, torso;
    }

    /// <summary>Everything the app needs to render one frame. Produced once per PoseFrame.</summary>
    [Serializable]
    public sealed class FrameResult
    {
        public double time;
        public string exerciseId;
        /// <summary>"left"/"right" for asymmetric poses (front/standing leg), null for symmetric.</summary>
        public string side;
        public JointStatus[] joints = new JointStatus[Joints.Count];
        public List<CheckResult> checks = new List<CheckResult>();
        /// <summary>At most one tip at a time; null when everything is fine or not judged.</summary>
        public ActiveTip tip;
        /// <summary>0..100 for the current rep/hold; -1 when not available.</summary>
        public float score = -1;
        public RepPhase phase;
        public int repCount;
        public List<EngineEvent> events = new List<EngineEvent>();
        /// <summary>
        /// Correct pose rebuilt on the user's calibrated skeleton, in the same body space as the input
        /// (Pelvis-aligned). Null until calibration is done. Drives the Personal Ghost.
        /// </summary>
        public PoseFrame reference;
    }
}
