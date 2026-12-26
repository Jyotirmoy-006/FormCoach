using System.Collections.Generic;
using FormCoach.PoseEngine;
using UnityEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Holds every exercise rule file so they are packed into the APK.
    /// The asset is (re)built automatically by RuleLibraryBuilder from Assets/FormCoach/PoseEngine/Rules/*.json,
    /// so new rule files (e.g. from Teach Mode) are picked up without code changes.
    /// </summary>
    [CreateAssetMenu(menuName = "FormCoach/Rule Library")]
    public sealed class RuleLibrary : ScriptableObject
    {
        public const string ResourcePath = "FormCoachRuleLibrary";

        public TextAsset[] ruleFiles = new TextAsset[0];

        Dictionary<string, PoseRuleSet> _cache;

        public static RuleLibrary Load()
        {
            var lib = Resources.Load<RuleLibrary>(ResourcePath);
            if (lib == null) Debug.LogError("[FormCoach] RuleLibrary asset missing from Resources.");
            return lib;
        }

        /// <summary>Rule set by pose id ("squat", "warrior2", "tree"), or null if not found.</summary>
        public PoseRuleSet Get(string pose)
        {
            if (_cache == null)
            {
                _cache = new Dictionary<string, PoseRuleSet>();
                foreach (var file in ruleFiles)
                {
                    if (file == null) continue;
                    try
                    {
                        var rule = RuleLoader.LoadFromJson(file.text);
                        _cache[rule.Pose] = rule;
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"[FormCoach] Invalid rule file {file.name}: {e.Message}");
                    }
                }
            }
            return _cache.TryGetValue(pose, out var r) ? r : null;
        }

        public IEnumerable<string> Poses
        {
            get
            {
                Get(string.Empty);
                return _cache.Keys;
            }
        }
    }
}
