using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FormCoach.App.Editor
{
    /// <summary>
    /// Keeps Resources/FormCoachRuleLibrary.asset in sync with Assets/FormCoach/PoseEngine/Rules/*.json.
    /// Runs on editor load, before every build, and from the FormCoach menu.
    /// </summary>
    [InitializeOnLoad]
    public sealed class RuleLibraryBuilder : IPreprocessBuildWithReport
    {
        const string RulesFolder = "Assets/FormCoach/PoseEngine/Rules";
        const string AssetPath = "Assets/FormCoach/App/Resources/" + RuleLibrary.ResourcePath + ".asset";

        public int callbackOrder => 0;

        static RuleLibraryBuilder() => EditorApplication.delayCall += () => Sync();

        public void OnPreprocessBuild(BuildReport report) => Sync();

        [MenuItem("FormCoach/Sync Rule Library")]
        public static void Sync()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var lib = AssetDatabase.LoadAssetAtPath<RuleLibrary>(AssetPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<RuleLibrary>();
                AssetDatabase.CreateAsset(lib, AssetPath);
            }

            var files = AssetDatabase.FindAssets("t:TextAsset", new[] { RulesFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".json"))
                .OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>)
                .ToArray();

            bool changed = lib.ruleFiles == null || !lib.ruleFiles.SequenceEqual(files);
            if (changed)
            {
                lib.ruleFiles = files;
                EditorUtility.SetDirty(lib);
                AssetDatabase.SaveAssets();
                Debug.Log($"[FormCoach] Rule library synced: {string.Join(", ", files.Select(f => f.name))}");
            }
        }
    }
}
