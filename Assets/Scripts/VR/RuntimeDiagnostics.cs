using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

/// <summary>On-screen runtime report for diagnosing iOS/VR scene and rendering failures.</summary>
public sealed class RuntimeDiagnostics : MonoBehaviour
{
    private const int MaxMessages = 8;
    private readonly Queue<string> recentMessages = new Queue<string>();
    private GUIStyle panelStyle;
    private GUIStyle textStyle;
    // Keep diagnostics out of the VR view by default. Press F9 in the Editor to show it.
    private bool visible;
    private string lastMessage = "No runtime errors captured.";
    private int capturedErrors;

    private void OnEnable() => Application.logMessageReceived += OnLogMessage;
    private void OnDisable() => Application.logMessageReceived -= OnLogMessage;

    private void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        lastMessage = condition;
        capturedErrors++;
        recentMessages.Enqueue(type + ": " + condition);
        while (recentMessages.Count > MaxMessages) recentMessages.Dequeue();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame) visible = !visible;
    }

    private void OnGUI()
    {
        if (!visible) return;
        EnsureStyles();

        Camera cam = Camera.main;
        ClassroomSceneBuilder builder = UnityEngine.Object.FindAnyObjectByType<ClassroomSceneBuilder>();
        StringBuilder report = new StringBuilder();
        report.AppendLine("VR CLASSROOM DIAGNOSTICS");
        report.AppendLine("Scene: " + SceneManager.GetActiveScene().name);
        report.AppendLine("Camera: " + (cam != null ? "FOUND" : "MISSING"));
        report.AppendLine("ClassroomSceneBuilder: " + (builder != null && builder.isActiveAndEnabled ? "ACTIVE" : "MISSING / DISABLED"));

        if (builder != null)
        {
            report.AppendLine("Builder status: " + builder.BuildStatus);
            report.AppendLine("Builder completed: " + builder.BuildCompleted);
            report.AppendLine("Selected shader: " + builder.SelectedShaderName);
            report.AppendLine("Lit Template: " + (builder.litTemplate != null ? builder.litTemplate.name : "NOT ASSIGNED"));
            report.AppendLine("Template Shader: " + (builder.litTemplate != null && builder.litTemplate.shader != null ? builder.litTemplate.shader.name : "MISSING"));
        }

        report.AppendLine("Render Pipeline: " + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().Name : "Built-in / NONE"));
        XRGeneralSettings xr = XRGeneralSettings.Instance;
        report.AppendLine("XR Loader: " + (xr != null && xr.Manager != null && xr.Manager.activeLoader != null
            ? xr.Manager.activeLoader.name : "NOT ACTIVE"));
        report.AppendLine("Unity errors captured: " + capturedErrors);
        report.AppendLine("Last Unity error: " + lastMessage);
        foreach (string message in recentMessages) report.AppendLine(message);
        report.AppendLine("Tap panel to hide. Restart app to show again.");

        Rect rect = new Rect(18f, 18f, Mathf.Min(Screen.width - 36f, 760f), Mathf.Min(Screen.height - 36f, 430f));
        GUI.Box(rect, GUIContent.none, panelStyle);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, rect.height - 20f), report.ToString(), textStyle);
        if (Event.current.type == EventType.TouchDown && rect.Contains(Event.current.mousePosition))
        {
            visible = false;
            Event.current.Use();
        }
    }

    private void EnsureStyles()
    {
        if (panelStyle != null) return;
        panelStyle = new GUIStyle(GUI.skin.box);
        panelStyle.normal.background = MakeTexture(new Color(0.02f, 0.03f, 0.04f, 0.9f));
        textStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp(Screen.height / 42, 16, 28),
            wordWrap = true,
            richText = true,
            alignment = TextAnchor.UpperLeft
        };
        textStyle.normal.textColor = new Color(1f, 0.82f, 0.25f, 1f);
    }

    private static Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
