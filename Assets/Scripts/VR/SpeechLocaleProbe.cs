using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Small iOS-only experiment: feed one spoken turn to vi-VN and en-US Speech tasks.</summary>
public sealed class SpeechLocaleProbe : MonoBehaviour
{
#if UNITY_EDITOR
    [SerializeField] private bool editorSimulation = true;
#endif
    [SerializeField] private float panelDistance = 1.25f;
    [SerializeField] private float controlButtonHeight = -0.48f;
    private static readonly ConcurrentQueue<string> Events = new ConcurrentQueue<string>();
    private TextMesh panel;
    private TextMesh controlButton;
    private Collider controlCollider;
    private Camera hudCamera;
    private bool panelVisible;
    private bool recording;
    private bool awaitingFinal;
    private int turnId;
    private string status = "Chạm màn hình để bắt đầu lượt nói";
    private string viText = "(chưa có kết quả)";
    private string enText = "(chưa có kết quả)";
    private string chosen = "Chưa chọn";
    private string viConfidence = "không có";
    private string enConfidence = "không có";
    private string viProcessing = "chưa xác định";
    private string enProcessing = "chưa xác định";
    private bool viFinal;
    private bool enFinal;
    private float downAt;
    private Vector2 downPosition;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void SpeechProbeStart(int turn, string gameObjectName, string callbackName);
    [DllImport("__Internal")] private static extern void SpeechProbeStop(int turn);
#endif

    [Serializable] private class ProbeResult
    {
        public string kind;
        public int turn;
        public string locale;
        public string text;
        public float confidence;
        public bool hasConfidence;
        public bool final;
        public bool supportsOnDevice;
        public bool viSupportsOnDevice;
        public bool enSupportsOnDevice;
        public string message;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnMainCamera()
    {
        var cam = Camera.main;
        if (cam != null && cam.GetComponent<SpeechLocaleProbe>() == null)
            cam.gameObject.AddComponent<SpeechLocaleProbe>();
    }

    private void Start()
    {
        hudCamera = Camera.main;
        if (!hudCamera) { enabled = false; Debug.LogError("[SpeechProbe] Main Camera not found."); return; }
        var root = new GameObject("Speech Locale Probe HUD");
        root.transform.SetParent(hudCamera.transform, false);
        root.transform.localPosition = new Vector3(0f, 0f, panelDistance);
        root.transform.localRotation = Quaternion.identity;
        panel = root.AddComponent<TextMesh>();
        panel.anchor = TextAnchor.MiddleCenter;
        panel.alignment = TextAlignment.Center;
        panel.fontSize = 42;
        panel.characterSize = 0.008f;
        panel.richText = true;
        panel.color = Color.white;
        panel.text = "Speech locale probe";
        panel.gameObject.SetActive(false);

        var buttonObject = new GameObject("Speech HUD Toggle Button");
        buttonObject.transform.SetParent(hudCamera.transform, false);
        buttonObject.transform.localPosition = new Vector3(0f, controlButtonHeight, panelDistance);
        controlButton = buttonObject.AddComponent<TextMesh>();
        controlButton.anchor = TextAnchor.MiddleCenter;
        controlButton.alignment = TextAlignment.Center;
        controlButton.fontSize = 36;
        controlButton.characterSize = 0.006f;
        controlButton.color = new Color(1f, 0.85f, 0.25f, 1f);
        controlButton.text = "[ HIỆN CHỮ ]";
        controlCollider = buttonObject.AddComponent<BoxCollider>();
        ((BoxCollider)controlCollider).size = new Vector3(0.62f, 0.16f, 0.06f);
        RefreshPanel();
    }

    private void Update()
    {
        while (Events.TryDequeue(out var payload)) HandlePayload(payload);
        if (TouchBegan(out var pos)) { downAt = Time.unscaledTime; downPosition = pos; }
        if (TouchEnded(out var end))
        {
            var duration = Time.unscaledTime - downAt;
            if (duration < 2.7f && Vector2.Distance(end, downPosition) < 35f && !InCardboardCorner(end))
            {
                if (HitControlButton(end))
                {
                    panelVisible = !panelVisible;
                    panel.gameObject.SetActive(panelVisible);
                    controlButton.text = panelVisible ? "[ ẨN CHỮ ]" : "[ HIỆN CHỮ ]";
                    RefreshPanel();
                }
                else if (panelVisible) ToggleTurn();
            }
        }
#if UNITY_EDITOR
        if (editorSimulation && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            ToggleTurn();
            if (!recording) { viText = "Hôm nay em xin trình bày về năng lượng mặt trời."; enText = "Today I will talk about solar energy."; viConfidence = "0.91"; enConfidence = "0.42"; chosen = "vi-VN (mô phỏng)"; status = "Đã kết thúc lượt (Editor giả lập)"; RefreshPanel(); }
        }
#endif
    }

    private static bool TouchBegan(out Vector2 pos)
    {
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) { pos = Touchscreen.current.primaryTouch.position.ReadValue(); return true; }
#if UNITY_EDITOR
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) { pos = Mouse.current.position.ReadValue(); return true; }
#endif
        pos = default; return false;
    }
    private static bool TouchEnded(out Vector2 pos)
    {
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasReleasedThisFrame) { pos = Touchscreen.current.primaryTouch.position.ReadValue(); return true; }
#if UNITY_EDITOR
        if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame) { pos = Mouse.current.position.ReadValue(); return true; }
#endif
        pos = default; return false;
    }
    private bool InCardboardCorner(Vector2 p) => p.x >= Screen.width * .78f && p.y >= Screen.height * .78f;
    private bool HitControlButton(Vector2 screenPosition)
    {
        if (hudCamera == null || controlCollider == null) return false;
        Ray ray = hudCamera.ScreenPointToRay(screenPosition);
        return controlCollider.Raycast(ray, out _, panelDistance + 0.5f);
    }

    private void ToggleTurn()
    {
        if (awaitingFinal) return;
        if (!recording)
        {
            recording = true; viFinal = enFinal = false; turnId++;
            viText = "đang nhận diện…"; enText = "đang nhận diện…"; chosen = "đang chờ"; viConfidence = enConfidence = "không có";
            viProcessing = enProcessing = "đang kiểm tra"; status = "ĐANG NGHE — chạm để kết thúc";
#if UNITY_IOS && !UNITY_EDITOR
            SpeechProbeStart(turnId, gameObject.name, nameof(OnNativeEvent));
#else
            status = "Chế độ Editor: nhấn Space để mô phỏng; nhận diện thật cần iPhone";
#endif
        }
        else
        {
            recording = false; awaitingFinal = true; status = "Đang chờ kết quả cuối từ hai bộ…";
#if UNITY_IOS && !UNITY_EDITOR
            SpeechProbeStop(turnId);
#else
            awaitingFinal = false;
#endif
        }
        RefreshPanel();
    }

    public void OnNativeEvent(string json) => Events.Enqueue(json);
    private void HandlePayload(string json)
    {
        ProbeResult e;
        try { e = JsonUtility.FromJson<ProbeResult>(json); } catch { status = "Lỗi: không đọc được phản hồi iOS"; RefreshPanel(); return; }
        if (e == null) return;
        if (e.turn != turnId) return;
        if (e.kind == "result")
        {
            if (e.locale == "vi-VN") { viText = string.IsNullOrEmpty(e.text) ? "(không nhận ra lời nói)" : e.text; viConfidence = e.hasConfidence ? e.confidence.ToString("0.00") : "không có"; viProcessing = e.supportsOnDevice ? "trên thiết bị yêu cầu" : "có thể dùng mạng Apple"; viFinal |= e.final; }
            else { enText = string.IsNullOrEmpty(e.text) ? "(không nhận ra lời nói)" : e.text; enConfidence = e.hasConfidence ? e.confidence.ToString("0.00") : "không có"; enProcessing = e.supportsOnDevice ? "trên thiết bị yêu cầu" : "có thể dùng mạng Apple"; enFinal |= e.final; }
            ChooseWhenComplete();
            status = awaitingFinal ? "Đang nhận diện / chờ kết quả cuối…" : "Đã nhận kết quả — lựa chọn chỉ là thử nghiệm";
        }
        else if (e.kind == "started") { viProcessing = e.viSupportsOnDevice ? "trên thiết bị" : "qua mạng nếu cần"; enProcessing = e.enSupportsOnDevice ? "trên thiết bị" : "qua mạng nếu cần"; status = "ĐANG NGHE — chạm để kết thúc"; }
        else if (e.kind == "startError") { recording = false; awaitingFinal = false; status = "Không thể bắt đầu: " + e.message; }
        else if (e.kind == "localeError" || e.kind == "localeTimeout") { if (e.locale == "vi-VN") { viText = "(" + e.message + ")"; viFinal = true; } else { enText = "(" + e.message + ")"; enFinal = true; } ChooseWhenComplete(); status = "Một bộ nhận diện không trả kết quả bình thường"; }
        else if (e.kind == "finished") { recording = false; awaitingFinal = false; ChooseWhenComplete(); status = "Lượt hoàn tất"; }
        RefreshPanel();
    }
    private void ChooseWhenComplete()
    {
        if (!(viFinal && enFinal)) return;
        bool viHas = !string.IsNullOrWhiteSpace(viText) && !viText.StartsWith("(") && !viText.StartsWith("đang");
        bool enHas = !string.IsNullOrWhiteSpace(enText) && !enText.StartsWith("(") && !enText.StartsWith("đang");
        if (viHas && !enHas) chosen = "vi-VN (heuristic)";
        else if (enHas && !viHas) chosen = "en-US (heuristic)";
        else if (viHas && enHas && float.TryParse(viConfidence, out var vc) && float.TryParse(enConfidence, out var ec) && vc != ec)
            chosen = ec > vc ? "en-US (heuristic)" : "vi-VN (heuristic)";
        else chosen = "Chưa thể chọn đáng tin cậy";
    }
    private void RefreshPanel()
    {
        if (!panel) return;
        panel.text = "SPEECH LOCALE PROBE\n" + status + "\n\nvi-VN: " + viText + "\nĐộ tin cậy: " + viConfidence + " | " + viProcessing + "\n\nen-US: " + enText + "\nĐộ tin cậy: " + enConfidence + " | " + enProcessing + "\n\nNgôn ngữ được chọn: " + chosen + "\nChạm ngắn ngoài nút: bắt đầu / kết thúc";
    }
    private void OnDestroy()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (recording || awaitingFinal) SpeechProbeStop(turnId);
#endif
    }
}
