// FormCoach shared contract v1 (see docs/CONTRACT.md). Seams between input, engine and app.
namespace FormCoach.Core
{
    /// <summary>Any body input: clip player, simulator, Sensor Bridge, PICO trackers.</summary>
    public interface IPoseSource
    {
        PoseSource Kind { get; }
        bool IsRunning { get; }
        /// <summary>Latest frame since the last call, or false if none arrived. Never blocks.</summary>
        bool TryGetLatest(out PoseFrame frame);
    }

    /// <summary>The form engine (engine side owns the implementation).</summary>
    public interface IFormEngine
    {
        /// <summary>Load an exercise definition (rule file JSON text). Throws FormatException on invalid rules.</summary>
        void LoadExercise(string ruleJson);
        string ExerciseId { get; }
        /// <summary>Start a new 5 s standing calibration; results arrive via events and FrameResult.</summary>
        void BeginCalibration();
        BodyCalibration Calibration { get; }
        /// <summary>Process one frame. Must not allocate per frame beyond the returned result in steady state.</summary>
        FrameResult Process(PoseFrame frame);
        void Reset();
    }
}
