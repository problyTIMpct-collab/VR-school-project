#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager.UI;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using PackageMetadata = UnityEditor.PackageManager.PackageInfo;

/// <summary>
/// One-click setup for Google Cardboard head tracking on iOS.
///
/// Runs automatically after each domain reload (at most MaxAutomaticAttempts times per
/// editor session while something is failing) and can be re-run from the menu
/// "VR School > Setup iOS Cardboard Head Tracking".
///
/// Design rules:
///  - Idempotent: running it twice changes nothing the second time.
///  - Non-destructive: never replaces an existing XR settings asset, never wipes the
///    user's build scene list, never overwrites a bundle id the user has already set
///    (the menu command is the explicit "force" path for the bundle id).
///  - Every step is isolated, so one failure cannot stop the others, and every failure
///    explains what to do next.
/// </summary>
[InitializeOnLoad]
internal static class CardboardProjectSetup
{
    private const string LogPrefix = "[Cardboard Setup] ";

    private const string PackageName = "com.google.xr.cardboard";
    private const string InputSystemPackageName = "com.unity.inputsystem";
    private const string LoaderType = "Google.XR.Cardboard.XRLoader";
    private const string SampleDisplayName = "Hello Cardboard";
    private const string SceneFileName = "HelloCardboard.unity";

    private const string XrSettingsFolder = "Assets/XR";
    private const string XrSettingsAssetPath = XrSettingsFolder + "/XRGeneralSettingsPerBuildTarget.asset";
    private const string XrSettingsConfigKey = "com.unity.xr.management.settings";

    private const string BundleIdentifier = "com.problytim.vrschool.headtracking";
    private const string CameraUsageDescription =
        "Camera access is used only to scan the Cardboard viewer QR code and for optional facial controls.";

    // SessionState is cleared when the editor closes, so every new editor session re-verifies.
    private const string DoneKey = "VRSchool.CardboardProjectSetup.v3.Done";
    private const string AttemptsKey = "VRSchool.CardboardProjectSetup.v3.Attempts";
    private const int MaxAutomaticAttempts = 3;

    private static bool s_WaitingForIdle;
    private static bool s_ManualRequested;

    static CardboardProjectSetup()
    {
        RunWhenEditorIsIdle(false);
    }

    [MenuItem("VR School/Setup iOS Cardboard Head Tracking")]
    private static void RunFromMenu()
    {
        SessionState.SetBool(DoneKey, false);
        SessionState.SetInt(AttemptsKey, 0);
        RunWhenEditorIsIdle(true);
    }

    // ------------------------------------------------------------------ scheduling

    /// <summary>
    /// Waits (without blocking) until the editor is not compiling, importing assets or in
    /// play mode. The previous version simply gave up if the editor happened to be busy.
    /// </summary>
    private static void RunWhenEditorIsIdle(bool manual)
    {
        s_ManualRequested |= manual;
        if (s_WaitingForIdle) return;

        s_WaitingForIdle = true;
        EditorApplication.update += WaitForIdleThenRun;
    }

    private static void WaitForIdleThenRun()
    {
        if (EditorApplication.isCompiling ||
            EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        EditorApplication.update -= WaitForIdleThenRun;
        s_WaitingForIdle = false;

        bool manual = s_ManualRequested;
        s_ManualRequested = false;
        Run(manual);
    }

    // ------------------------------------------------------------------ main flow

    private static void Run(bool manual)
    {
        if (!manual)
        {
            if (SessionState.GetBool(DoneKey, false)) return;
            if (SessionState.GetInt(AttemptsKey, 0) >= MaxAutomaticAttempts) return;
        }

        PackageMetadata cardboard = FindCardboardPackage();
        if (cardboard == null)
        {
            // Not counted as an attempt: once Package Manager resolves the package the
            // domain reloads and this runs again by itself.
            Debug.LogWarning(LogPrefix + "The Cardboard package (" + PackageName + ") is not resolved yet. " +
                             "Wait for Package Manager to finish, or run VR School > Setup iOS Cardboard Head Tracking afterwards.");
            return;
        }

        int attempts = SessionState.GetInt(AttemptsKey, 0) + 1;
        SessionState.SetInt(AttemptsKey, attempts);

        // '&=' (not '&&') on purpose: every step runs even if an earlier one failed.
        bool ok = true;
        ok &= RunStep("Player settings", () => ConfigurePlayerSettings(manual));
        ok &= RunStep("iOS XR loader", ConfigureIosLoader);
        ok &= RunStep("Hello Cardboard sample", () => EnsureHelloCardboardScene(cardboard));
        RunStep("Input handling check", WarnAboutInputHandling); // advisory only, never fails the setup

        SessionState.SetBool(DoneKey, ok);

        if (ok)
        {
            Debug.Log(LogPrefix + "Done. Cardboard iOS loader, landscape orientation, IL2CPP and the Hello Cardboard scene are configured.");
        }
        else if (!manual && attempts >= MaxAutomaticAttempts)
        {
            Debug.LogError(LogPrefix + "Setup is still incomplete after " + attempts + " automatic attempts, so it will stop retrying " +
                           "this session. Fix the errors above, then run VR School > Setup iOS Cardboard Head Tracking.");
        }
        else
        {
            Debug.LogWarning(LogPrefix + "Setup is incomplete (see the messages above). It will retry on the next script reload, " +
                             "or run VR School > Setup iOS Cardboard Head Tracking.");
        }
    }

    private static bool RunStep(string stepName, Func<bool> step)
    {
        try
        {
            return step();
        }
        catch (Exception exception)
        {
            Debug.LogError(LogPrefix + "Step '" + stepName + "' threw an exception: " + exception);
            return false;
        }
    }

    private static PackageMetadata FindCardboardPackage()
    {
        try
        {
            return PackageMetadata.GetAllRegisteredPackages().FirstOrDefault(package => package.name == PackageName);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(LogPrefix + "Could not query registered packages: " + exception.Message);
            return null;
        }
    }

    // ------------------------------------------------------------------ player settings

    private static bool ConfigurePlayerSettings(bool manual)
    {
        // Only write values that differ, so a no-op run does not dirty ProjectSettings.
        if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        if (PlayerSettings.allowedAutorotateToPortrait)
            PlayerSettings.allowedAutorotateToPortrait = false;
        if (PlayerSettings.allowedAutorotateToPortraitUpsideDown)
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        if (!PlayerSettings.allowedAutorotateToLandscapeLeft)
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        if (!PlayerSettings.allowedAutorotateToLandscapeRight)
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

        NamedBuildTarget ios = NamedBuildTarget.iOS;

        // Do not clobber an identifier the user chose on purpose (e.g. one tied to their
        // Apple Developer account). Fill it in only if it is still a Unity placeholder,
        // or when the user explicitly runs the menu command.
        string currentId = PlayerSettings.GetApplicationIdentifier(ios);
        if ((manual || IsPlaceholderIdentifier(currentId)) && currentId != BundleIdentifier)
            PlayerSettings.SetApplicationIdentifier(ios, BundleIdentifier);

        // iOS only supports IL2CPP, so this is always safe to enforce.
        if (PlayerSettings.GetScriptingBackend(ios) != ScriptingImplementation.IL2CPP)
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP);

        if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.cameraUsageDescription))
            PlayerSettings.iOS.cameraUsageDescription = CameraUsageDescription;

        return true;
    }

    private static bool IsPlaceholderIdentifier(string identifier)
    {
        return string.IsNullOrWhiteSpace(identifier) ||
               identifier.StartsWith("com.DefaultCompany.", StringComparison.OrdinalIgnoreCase) ||
               identifier.Equals("com.Company.ProductName", StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------ XR loader

    private static bool ConfigureIosLoader()
    {
        const BuildTargetGroup targetGroup = BuildTargetGroup.iOS;

        if (!BuildPipeline.IsBuildTargetSupported(targetGroup, BuildTarget.iOS))
        {
            Debug.LogWarning(LogPrefix + "iOS Build Support is not installed for this Unity version. " +
                             "Add it in Unity Hub > Installs > (your version) > Add modules > iOS Build Support. " +
                             "Setup will still try to configure the loader.");
        }

        XRGeneralSettingsPerBuildTarget perTarget = GetOrCreateXrSettingsAsset();
        if (perTarget == null)
        {
            Debug.LogError(LogPrefix + "Could not find or create the XR Plug-in Management settings asset. " +
                           "Install 'XR Plug-in Management' in Package Manager, then run VR School > Setup iOS Cardboard Head Tracking.");
            return false;
        }

        XRGeneralSettings general = EnsureGeneralSettings(perTarget, targetGroup);
        if (general == null || general.Manager == null)
        {
            Debug.LogError(LogPrefix + "XR Plug-in Management could not create the iOS XR settings. " +
                           "Open Project Settings > XR Plug-in Management once, then run the setup again.");
            return false;
        }

        if (!general.InitManagerOnStart)
        {
            general.InitManagerOnStart = true;
            EditorUtility.SetDirty(general);
        }

        XRManagerSettings manager = general.Manager;
        bool loaderAlreadyActive = manager.activeLoaders.Any(
            loader => loader != null && loader.GetType().FullName == LoaderType);

        if (!loaderAlreadyActive)
        {
            bool assigned = XRPackageMetadataStore.AssignLoader(manager, LoaderType, targetGroup);
            if (!assigned)
            {
                Debug.LogError(LogPrefix + "Could not assign the Google Cardboard XR Loader for iOS. Things to check: " +
                               "(1) close the Project Settings window, because AssignLoader is known to fail while the " +
                               "XR Plug-in Management page is open; (2) make sure iOS Build Support is installed; " +
                               "(3) then run VR School > Setup iOS Cardboard Head Tracking again.");
                return false;
            }
        }

        EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(perTarget);
        AssetDatabase.SaveAssets();
        return true;
    }

    /// <summary>
    /// Returns the project's existing XR settings asset. The previous version always used
    /// "Assets/XRGeneralSettingsPerBuildTarget.asset" and registered it with overwrite=true,
    /// which would silently replace a real asset that XR Plug-in Management had already
    /// created (usually under Assets/XR).
    /// </summary>
    private static XRGeneralSettingsPerBuildTarget GetOrCreateXrSettingsAsset()
    {
        XRGeneralSettingsPerBuildTarget asset;

        // 1. The asset Unity already considers "the" XR settings for this project.
        if (EditorBuildSettings.TryGetConfigObject(XrSettingsConfigKey, out asset) && asset != null)
            return asset;

        // 2. Any such asset that exists in the project but is not registered yet.
        string existingPath = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(path => path.StartsWith("Assets/", StringComparison.Ordinal));
        if (!string.IsNullOrEmpty(existingPath))
            asset = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(existingPath);

        // 3. Otherwise create one in the standard location.
        if (asset == null)
        {
            if (!AssetDatabase.IsValidFolder(XrSettingsFolder))
                AssetDatabase.CreateFolder("Assets", "XR");

            asset = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(XrSettingsAssetPath));
        }

        EditorBuildSettings.AddConfigObject(XrSettingsConfigKey, asset, true);
        return asset;
    }

    /// <summary>
    /// Makes sure the XRGeneralSettings + XRManagerSettings pair exists for the target.
    /// Prefers XR Management's own creation methods (present since package 4.2) so the
    /// result matches what the Project Settings UI would create, and falls back to creating
    /// the sub-assets by hand on older versions.
    /// </summary>
    private static XRGeneralSettings EnsureGeneralSettings(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup targetGroup)
    {
        XRGeneralSettings general = perTarget.SettingsForBuildTarget(targetGroup);
        if (general == null)
        {
            TryInvokeXrManagementMethod(perTarget, "CreateDefaultSettingsForBuildTarget", targetGroup);
            general = perTarget.SettingsForBuildTarget(targetGroup);
        }
        if (general == null)
        {
            general = ScriptableObject.CreateInstance<XRGeneralSettings>();
            general.name = targetGroup + " Settings";
            AssetDatabase.AddObjectToAsset(general, perTarget);
            perTarget.SetSettingsForBuildTarget(targetGroup, general);
        }

        if (general.Manager == null)
        {
            TryInvokeXrManagementMethod(perTarget, "CreateDefaultManagerSettingsForBuildTarget", targetGroup);
        }
        if (general.Manager == null)
        {
            XRManagerSettings manager = ScriptableObject.CreateInstance<XRManagerSettings>();
            manager.name = targetGroup + " Providers";
            AssetDatabase.AddObjectToAsset(manager, perTarget);
            general.Manager = manager;
        }

        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(perTarget);
        return general;
    }

    private static bool TryInvokeXrManagementMethod(XRGeneralSettingsPerBuildTarget target, string methodName, BuildTargetGroup targetGroup)
    {
        MethodInfo method = typeof(XRGeneralSettingsPerBuildTarget).GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(BuildTargetGroup) },
            null);
        if (method == null) return false; // older XR Management: caller falls back to manual creation

        try
        {
            method.Invoke(target, new object[] { targetGroup });
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning(LogPrefix + "XR Management's " + methodName + " failed (" + exception.Message + "); using the fallback.");
            return false;
        }
    }

    // ------------------------------------------------------------------ Hello Cardboard sample

    private static bool EnsureHelloCardboardScene(PackageMetadata cardboard)
    {
        // Check first: importing the sample a second time (e.g. after a package version bump,
        // or if the user already imported it from Package Manager) duplicates its assets.
        string scenePath = FindHelloCardboardScene();

        if (string.IsNullOrEmpty(scenePath))
        {
            TryImportViaPackageManager(cardboard);
            scenePath = FindHelloCardboardScene();
        }

        if (string.IsNullOrEmpty(scenePath))
        {
            TryCopyFromPackageFolder(cardboard);
            scenePath = FindHelloCardboardScene();
        }

        if (string.IsNullOrEmpty(scenePath))
        {
            Debug.LogError(LogPrefix + "Hello Cardboard sample could not be imported. In Package Manager, select " +
                           "'Google Cardboard XR Plugin', expand Samples, import 'Hello Cardboard', then run " +
                           "VR School > Setup iOS Cardboard Head Tracking.");
            return false;
        }

        AddSceneToBuildSettings(scenePath);
        return true;
    }

    private static void TryImportViaPackageManager(PackageMetadata cardboard)
    {
        try
        {
            // NOTE: Sample is a struct, so it can never be null. FirstOrDefault() on a
            // sequence of structs returns default(Sample) when nothing matches, which is why
            // "sample != null" does not compile. Iterate and stop at the first match instead.
            foreach (Sample sample in Sample.FindByPackage(PackageName, cardboard.version))
            {
                if (string.IsNullOrEmpty(sample.displayName) ||
                    sample.displayName.IndexOf(SampleDisplayName, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (!sample.isImported)
                    sample.Import(Sample.ImportOptions.HideImportWindow);
                break;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning(LogPrefix + "Package Manager sample import failed (" + exception.Message + "). Trying a direct copy instead.");
        }

        AssetDatabase.Refresh();
    }

    /// <summary>
    /// Fallback for when Package Manager's sample registry returns nothing even though the
    /// package ships Samples~/... . Finds the sample folder by locating HelloCardboard.unity
    /// instead of hard-coding the folder name.
    /// </summary>
    private static void TryCopyFromPackageFolder(PackageMetadata cardboard)
    {
        try
        {
            string samplesRoot = Path.Combine(cardboard.resolvedPath, "Samples~");
            if (!Directory.Exists(samplesRoot)) return;

            string sceneFile = Directory.GetFiles(samplesRoot, SceneFileName, SearchOption.AllDirectories).FirstOrDefault();
            if (sceneFile == null) return;

            string relative = sceneFile.Substring(samplesRoot.Length).TrimStart('/', '\\');
            string[] parts = relative.Split('/', '\\');
            string sourceFolder = parts.Length > 1 ? Path.Combine(samplesRoot, parts[0]) : samplesRoot;

            string destination = "Assets/Samples/Google Cardboard/" + cardboard.version + "/" + SampleDisplayName;
            if (Directory.Exists(destination)) return; // never overwrite existing user files

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            FileUtil.CopyFileOrDirectory(sourceFolder, destination);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(LogPrefix + "Copying the sample from the package folder failed: " + exception.Message);
        }

        AssetDatabase.Refresh();
    }

    private static string FindHelloCardboardScene()
    {
        return AssetDatabase.FindAssets("HelloCardboard t:Scene", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => string.Equals(Path.GetFileName(path), SceneFileName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path.StartsWith("Assets/Samples/", StringComparison.Ordinal) ? 0 : 1)
            .FirstOrDefault();
    }

    /// <summary>
    /// Adds (or re-enables) the scene without discarding the user's own scenes. The previous
    /// version replaced the whole list, which wiped the user's scenes at every editor start.
    /// </summary>
    private static void AddSceneToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();

        // Drop stale entries pointing at deleted scenes; they only cause build warnings/errors.
        bool changed = scenes.RemoveAll(entry => string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(entry.path))) > 0;

        EditorBuildSettingsScene existing = scenes.FirstOrDefault(entry => entry.path == scenePath);
        if (existing == null)
        {
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            changed = true;
        }
        else if (!existing.enabled)
        {
            existing.enabled = true;
            changed = true;
        }

        if (changed)
        {
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }

    // ------------------------------------------------------------------ advisory checks

    /// <summary>
    /// Google's Unity quickstart asks for "Active Input Handling = Input System Package (New)".
    /// Changing that setting forces an editor restart, so this only warns.
    /// </summary>
    private static bool WarnAboutInputHandling()
    {
        bool hasInputSystem = PackageMetadata.GetAllRegisteredPackages()
            .Any(package => package.name == InputSystemPackageName);
        if (!hasInputSystem)
        {
            Debug.LogWarning(LogPrefix + "The Input System package is not installed. Google's Cardboard quickstart uses it: " +
                             "install it from Package Manager > Unity Registry > Input System.");
        }

        UnityEngine.Object[] projectSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (projectSettings != null && projectSettings.Length > 0 && projectSettings[0] != null)
        {
            using (SerializedObject serialized = new SerializedObject(projectSettings[0]))
            {
                // 0 = Input Manager (Old), 1 = Input System Package (New), 2 = Both
                SerializedProperty handler = serialized.FindProperty("activeInputHandler");
                if (handler != null && handler.intValue == 0)
                {
                    Debug.LogWarning(LogPrefix + "Active Input Handling is 'Input Manager (Old)'. Google's quickstart selects " +
                                     "'Input System Package (New)': Edit > Project Settings > Player > Other Settings > " +
                                     "Active Input Handling (Unity will ask to restart).");
                }
            }
        }

        return true;
    }
}
#endif
