//-----------------------------------------------------------------------
// <copyright file="CardboardStartup.cs" company="Google LLC">
// Copyright 2020 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// </copyright>
//-----------------------------------------------------------------------

using Google.XR.Cardboard;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.XR.Management;

/// <summary>
/// Initializes Cardboard XR Plugin.
/// </summary>
public class CardboardStartup : MonoBehaviour
{
    private Camera mainCamera;
    private const float DefaultFieldOfView = 60.0f;

    /// <summary>
    /// Start is called before the first frame update.
    /// </summary>
    public void Start()
    {
        mainCamera = Camera.main;

        // Configures the app to not shut down the screen and sets the brightness to maximum.
        // Brightness control is expected to work only in iOS, see:
        // https://docs.unity3d.com/ScriptReference/Screen-brightness.html.
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.brightness = 1.0f;

        // Checks if the device parameters are stored and scans them if not.
        if (!Api.HasDeviceParams())
        {
            Api.ScanDeviceParams();
        }
    }

    /// <summary>
    /// Update is called once per frame.
    /// </summary>
    public void Update()
    {
#if UNITY_EDITOR
        // The Cardboard XR loader is not initialized in the Editor. The Cardboard
        // input and screen-parameter APIs below are only valid on a running device.
#else
        XRGeneralSettings generalSettings = XRGeneralSettings.Instance;
        XRManagerSettings manager = generalSettings != null ? generalSettings.Manager : null;
        bool isVrModeEnabled = manager != null && manager.isInitializationComplete;

        if (isVrModeEnabled)
        {
            if (Api.IsCloseButtonPressed)
            {
                StopXR(manager);
                return;
            }

            if (Api.IsGearButtonPressed)
                Api.ScanDeviceParams();

            if (Api.IsTriggerHeldPressed)
                Api.Recenter();

            if (Api.HasNewDeviceParams())
                Api.ReloadDeviceParams();

            Api.UpdateScreenParams();
        }
        else if (WasScreenTouched())
        {
            StartCoroutine(StartXR(manager));
        }
#endif
    }

    private static TouchControl GetFirstTouchIfExists()
    {
        Touchscreen touchScreen = Touchscreen.current;
        if (touchScreen == null) return null;
        if (!touchScreen.enabled) InputSystem.EnableDevice(touchScreen);

        ReadOnlyArray<TouchControl> touches = touchScreen.touches;
        return touches.Count > 0 ? touches[0] : null;
    }

    private static bool WasScreenTouched()
    {
        TouchControl touch = GetFirstTouchIfExists();
        return touch != null && touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began;
    }

    private IEnumerator StartXR(XRManagerSettings manager)
    {
        if (manager == null || manager.isInitializationComplete) yield break;

        yield return manager.InitializeLoader();
        if (manager.activeLoader == null)
        {
            Debug.LogError("[CardboardStartup] Could not restart Cardboard XR.");
            yield break;
        }

        manager.StartSubsystems();
        if (Api.HasNewDeviceParams()) Api.ReloadDeviceParams();
    }

    private void StopXR(XRManagerSettings manager)
    {
        manager.StopSubsystems();
        manager.DeinitializeLoader();

        if (mainCamera != null)
        {
            mainCamera.ResetAspect();
            mainCamera.fieldOfView = DefaultFieldOfView;
        }
    }
}
