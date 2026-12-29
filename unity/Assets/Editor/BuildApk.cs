using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Command-line APK build for the PICO emulator and headset (ARM64).
// Usage: Unity.exe -batchmode -quit -projectPath <proj> -buildTarget Android -executeMethod BuildApk.Build
public static class BuildApk
{
    const string OutputPath = "Builds/FormCoach.apk";

    [MenuItem("FormCoach/Build APK")]
    public static void Build()
    {
        PlayerSettings.companyName = "FormCoach";
        PlayerSettings.productName = "FormCoach";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.formcoach.app");
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        // PICO SDK forces ARM64 at build; the x86_64 emulator runs it via libhoudini translation.
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.Android.forceInternetPermission = true; // Sensor Bridge (TCP)

        // Hands-only app: the PICO OS blocks launch ("ControllerOnly") unless the
        // manifest declares hand tracking. The PICO build processor writes
        // handtracking=1, removes the controller flag and adds HAND_TRACKING permission.
        var pico = ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig();
        pico.handTracking = true;
        pico.handTrackingSupportType = ByteDance.PICO.XR.HandTrackingSupport.HandsOnly;
        EditorUtility.SetDirty(pico);
        AssetDatabase.SaveAssets();

        // Pack every rule and clip JSON into the APK.
        FormCoach.App.Editor.RuleLibraryBuilder.Sync();
        FormCoach.App.Editor.ClipLibraryBuilder.Sync();

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        var scenes = System.Array.ConvertAll(
            System.Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });

        var summary = report.summary;
        Debug.Log($"[BuildApk] result={summary.result} size={summary.totalSize} errors={summary.totalErrors} path={OutputPath}");
        if (Application.isBatchMode)
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
