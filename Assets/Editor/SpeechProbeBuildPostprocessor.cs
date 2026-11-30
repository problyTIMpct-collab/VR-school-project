#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

public static class SpeechProbeBuildPostprocessor
{
    [PostProcessBuild(900)]
    public static void Configure(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        var plistPath = System.IO.Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetString("NSMicrophoneUsageDescription", "Micro được dùng trong lượt nói để nhận diện bài thuyết trình.");
        plist.root.SetString("NSSpeechRecognitionUsageDescription", "Giọng nói được gửi đến dịch vụ Nhận diện giọng nói của Apple để hiển thị bản chép lời.");
        plist.WriteToFile(plistPath);

        var projectPath = PBXProject.GetPBXProjectPath(path);
        var project = new PBXProject();
        project.ReadFromFile(projectPath);
        var targetGuid = project.GetUnityFrameworkTargetGuid();
        project.AddFrameworkToProject(targetGuid, "Speech.framework", false);
        project.AddFrameworkToProject(targetGuid, "AVFoundation.framework", false);
        project.WriteToFile(projectPath);
        Debug.Log("[SpeechProbe] Added microphone/speech usage strings and linked Speech/AVFoundation to UnityFramework.");
    }
}
#endif
