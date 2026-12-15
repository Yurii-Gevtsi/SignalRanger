using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class LocalUsbPhoneBuild
{
    [MenuItem("Tools/Build Local USB APK")]
    private static void Build()
    {
        string output = Path.GetFullPath("output/android-usb");
        Directory.CreateDirectory(output);
        string package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        string productName = PlayerSettings.productName;
        bool useCustomKeystore = PlayerSettings.Android.useCustomKeystore;
        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, package + ".usbtest");
            PlayerSettings.productName = productName + " USB";
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.Combine(output, "SignalRanger-USB.apk"),
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            File.WriteAllText(Path.Combine(output, "build-result.txt"),
                report.summary.result + "\nErrors: " + report.summary.totalErrors);
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(output, "build-result.txt"), error.ToString());
            throw;
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, package);
            PlayerSettings.productName = productName;
            PlayerSettings.Android.useCustomKeystore = useCustomKeystore;
            EditorUserBuildSettings.buildAppBundle = true;
        }
    }
}

