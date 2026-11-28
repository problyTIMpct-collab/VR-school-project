# VR School — Cardboard head-tracking build

Unity project scaffold for the first iPhone SE 2022 Cardboard test. It opens the official Hello Cardboard sample, uses the Cardboard XR provider for stereo/head pose, and targets landscape-only iOS. The local workspace is the Git repository root.

## Open in Unity

1. In Unity Hub → **Projects → Add → Add project from disk**, select this workspace folder and open it with **Unity 6000.6.10f1**. The installed template is URP 17.6.0.
2. Let Package Manager resolve `com.google.xr.cardboard` from the pinned Git revision in `Packages/manifest.json`.
3. `Assets/Editor/CardboardProjectSetup.cs` configures iOS landscape + IL2CPP, assigns the Cardboard XR loader for iOS, imports Hello Cardboard, and sets it as the startup build scene. If package resolution completed after the script ran, choose **VR School → Setup iOS Cardboard Head Tracking**.
4. Verify the provider under **Edit → Project Settings → XR Plug-in Management → iOS** and inspect the Hello Cardboard scene. This scaffold is intended for a physical iPhone/viewer; Windows Play Mode does not validate phone IMU tracking or lens distortion.

## Export Xcode project from Windows

1. In Unity 6, open **File → Build Profiles**, select iOS, switch to iOS and select **Build**.
2. Export to `Build/iOS` (the Actions workflow expects this directory). Add the sample scene if Unity does not show it in the scenes list.
3. Commit the exported Xcode project, including `.xcodeproj` and any generated `.xcworkspace`, Podfile/lockfile and source files. Do not commit Unity `Library/`, local caches, or signing credentials.

## Push to GitHub and get the unsigned IPA

Git LFS rules for art/audio/video source assets are already in `.gitattributes`. Install Git LFS before staging if it is not installed:

```powershell
git lfs install --local
git add -A
git commit -m "Initialize Cardboard head tracking project"
git remote add origin https://github.com/problyTIMpct-collab/VR-school-project.git
git branch -M main
git push -u origin main
```

If `origin` already exists, skip `git remote add`. If GitHub's default branch already contains an initial commit, fetch and rebase this branch before pushing; do not force-push. The workflow also supports **Actions → Build unsigned iOS IPA → Run workflow**. Download `VRSchool-unsigned-ipa` from the completed run's Artifacts and use Sideloadly to sign/install it with the Apple ID. The CI artifact is unsigned and cannot be installed directly until Sideloadly signs it.

## Build workflow

`.github/workflows/build-ipa.yml` runs on a macOS 15 GitHub-hosted runner. It runs `pod install` if the exported Xcode project has a Podfile, builds the `Unity-iPhone` scheme with signing disabled, packages `Payload/<app>.app` as `App.ipa`, and uploads it as a seven-day Actions artifact.

The GitHub repository URL is not configured as a local remote and this workspace does not have an Xcode/macOS toolchain. The workflow will produce the artifact after the exported Xcode project is pushed to that repository.
