#nullable enable
using System;
using System.IO;
using Newtonsoft.Json;

namespace FormCoach.PoseEngine
{
    public static class RuleLoader
    {
        // Newtonsoft matches property names case-insensitively and skips JSON comments by default,
        // which is what the previous System.Text.Json options did.
        private static readonly JsonSerializerSettings JsonOptions = new JsonSerializerSettings();

        public static PoseRuleSet LoadFromFile(string path)
        {
            var json = File.ReadAllText(path);
            return LoadFromJson(json);
        }

        public static PoseRuleSet LoadFromJson(string json)
        {
            var rule = JsonConvert.DeserializeObject<PoseRuleSet>(json, JsonOptions)
                ?? throw new InvalidDataException("Rule JSON deserialized to null.");

            Validate(rule);
            return rule;
        }

        public static void Validate(PoseRuleSet rule)
        {
            if (rule.Version != 1)
                throw new InvalidDataException($"Unsupported rule version: {rule.Version}. Expected 1.");
            if (string.IsNullOrWhiteSpace(rule.Pose))
                throw new InvalidDataException("Rule pose name is required.");
            if (rule.Checks is null || rule.Checks.Length == 0)
                throw new InvalidDataException("Rule must contain at least one check.");

            foreach (var check in rule.Checks)
            {
                if (string.IsNullOrWhiteSpace(check.Id))
                    throw new InvalidDataException("Each check requires an id.");
                if (!Enum.TryParse<CoreJoint>(check.AnchorJoint, out _))
                    throw new InvalidDataException($"Unknown anchorJoint '{check.AnchorJoint}' in check '{check.Id}'.");
                if (check.Joints is null || check.Joints.Length == 0)
                    throw new InvalidDataException($"Check '{check.Id}' must declare joints.");
                foreach (var j in check.Joints)
                {
                    if (!Enum.TryParse<CoreJoint>(j, out _))
                        throw new InvalidDataException($"Unknown joint '{j}' in check '{check.Id}'.");
                }
                if (check.TargetMin > check.TargetMax)
                    throw new InvalidDataException($"targetMin ({check.TargetMin}) > targetMax ({check.TargetMax}) in check '{check.Id}'.");
                if (check.Margin < 0f)
                    throw new InvalidDataException($"margin must be >= 0 in check '{check.Id}'.");
            }
        }
    }
}
