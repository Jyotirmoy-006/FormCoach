using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FormCoach.App.Editor
{
    /// <summary>
    /// Keeps Resources/FormCoachClipLibrary.asset in sync with Assets/FormCoach/Clips/*.json.
    /// Runs on editor load, before every build, and from the FormCoach menu.
    /// </summary>
    [InitializeOnLoad]
    public sealed class ClipLibraryBuilder : IPreprocessBuildWithReport
    {
        const string ClipsFolder = "Assets/FormCoach/Clips";
        const string AssetPath = "Assets/FormCoach/App/Resources/" + ClipLibrary.ResourcePath + ".asset";

        public int callbackOrder => 0;

        static ClipLibraryBuilder() => EditorApplication.delayCall += () => Sync();

        public void OnPreprocessBuild(BuildReport report) => Sync();

        [MenuItem("FormCoach/Sync Clip Library")]
        public static void Sync()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var lib = AssetDatabase.LoadAssetAtPath<ClipLibrary>(AssetPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ClipLibrary>();
                AssetDatabase.CreateAsset(lib, AssetPath);
            }

            var files = Directory.Exists(ClipsFolder)
                ? AssetDatabase.FindAssets("t:TextAsset", new[] { ClipsFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.EndsWith(".json"))
                    .OrderBy(p => p)
                    .Select(AssetDatabase.LoadAssetAtPath<TextAsset>)
                    .ToArray()
                : new TextAsset[0];

            bool changed = lib.clipFiles == null || !lib.clipFiles.SequenceEqual(files);
            if (changed)
            {
                lib.clipFiles = files;
                EditorUtility.SetDirty(lib);
                AssetDatabase.SaveAssets();
                Debug.Log($"[FormCoach] Clip library synced: {string.Join(", ", files.Select(f => f.name))}");
            }
        }
    }
}
