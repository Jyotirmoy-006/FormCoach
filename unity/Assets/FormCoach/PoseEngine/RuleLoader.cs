using System;
using System.IO;
using Newtonsoft.Json;

namespace FormCoach.PoseEngine
{
    public static class RuleLoader
    {
        private static readonly JsonSerializerSettings JsonOptions = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        public static PoseRuleSet LoadFromFile(string path)
        {
            string json = File.ReadAllText(path);
            return LoadFromJson(json);
        }

        public static PoseRuleSet LoadFromJson(string json)
        {
            PoseRuleSet? rule = JsonConvert.DeserializeObject<PoseRuleSet>(json, JsonOptions);
            if (rule == null)
            {
                throw new InvalidDataException("Rule JSON deserialized to null.");
            }

            Validate(rule);
            return rule;
        }

        public static void Validate(PoseRuleSet rule)
        {
            if (rule.Version != 1)
                throw new InvalidDataException("Unsupported rule version: " + rule.Version + ". Expected 1.");
            if (string.IsNullOrWhiteSpace(rule.Pose))
                throw new InvalidDataException("Rule pose name is required.");
            if (rule.Checks == null || rule.Checks.Length == 0)
                throw new InvalidDataException("Rule must contain at least one check.");

            for (int i = 0; i < rule.Checks.Length; i++)
            {
                RuleCheck check = rule.Checks[i];
                if (string.IsNullOrWhiteSpace(check.Id))
                    throw new InvalidDataException("Each check requires an id.");
                if (!Enum.TryParse<CoreJoint>(check.AnchorJoint, out _))
                    throw new InvalidDataException("Unknown anchorJoint '" + check.AnchorJoint + "' in check '" + check.Id + "'.");
                if (check.Joints == null || check.Joints.Length == 0)
                    throw new InvalidDataException("Check '" + check.Id + "' must declare joints.");
                for (int j = 0; j < check.Joints.Length; j++)
                {
                    if (!Enum.TryParse<CoreJoint>(check.Joints[j], out _))
                        throw new InvalidDataException("Unknown joint '" + check.Joints[j] + "' in check '" + check.Id + "'.");
                }
                if (check.TargetMin > check.TargetMax)
                    throw new InvalidDataException("targetMin > targetMax in check '" + check.Id + "'.");
                if (check.Margin < 0f)
                    throw new InvalidDataException("margin must be >= 0 in check '" + check.Id + "'.");
            }
        }
    }
}
