using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;

public class WasteScanController : MonoBehaviour
{
    public enum ScanModeState
    {
        ChatIdle,
        ScanFraming
    }

    [Serializable]
    private class GeminiResponse
    {
        public Candidate[] candidates;
    }

    [Serializable]
    private class Candidate
    {
        public Content content;
    }

    [Serializable]
    private class Content
    {
        public Part[] parts;
    }

    [Serializable]
    private class Part
    {
        public string text;
    }

    [Header("Gemini Vision Config")]
    [SerializeField] private string modelName = "gemini-3.5-flash-lite";
    [SerializeField] private string apiKey = "";
    [SerializeField] private int scanPointsReward = 10;
    [SerializeField] private int maxOutputTokens = 180;
    [SerializeField] private int requestTimeoutSeconds = 20;
    [SerializeField, Range(30, 90)] private int jpegQuality = 70;
    [SerializeField] private int maxCaptureDimension = 768;

    [Header("Mode & Flow")]
    [SerializeField] private bool autoReturnToChatAfterResult = true;
    [SerializeField] private float returnToChatDelaySeconds = 0.25f;
    [SerializeField] private bool hideBubbleDuringFraming = true;
    [SerializeField] private float frontSpawnDistance = 1.35f;
    [SerializeField] private float frontSpawnVerticalOffset = -0.18f;

    [Header("Mascot Spawn & Ground Detection")]
    [SerializeField] private Transform vuforiaGroundStage;
    [SerializeField] private VuforiaMascotAnchor vuforiaMascotAnchor;
    [SerializeField] private GameObject arMascotRoot;
    [SerializeField] private GameObject mascotSlotObject;
    [SerializeField] private RectTransform mascotSlotRect;
    [SerializeField] private Button spawnToggleButton;
    [SerializeField] private TMP_Text spawnToggleLabel;

    [Header("Clean Buttons & Panels")]
    [SerializeField] private Button modeToggleButton;
    [SerializeField] private TMP_Text modeToggleLabel;
    [SerializeField] private Button scanButton;
    [SerializeField] private Button cancelFramingButton;
    [SerializeField] private GameObject bottomChatPanel;

    [Header("HUD & AI Refs")]
    [SerializeField] private MascotBubble mascotBubble;
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private GeminiRagChatController chatController;
    [SerializeField] private ArHudController hudController;

    [Header("Mascot Slot Framing Layout")]
    [SerializeField] private Vector2 chatMascotAnchoredPos = new Vector2(0f, 160f);
    [SerializeField] private Vector2 chatMascotScale = Vector2.one;
    [SerializeField] private Vector2 framingMascotAnchoredPos = new Vector2(-340f, 520f);
    [SerializeField] private Vector2 framingMascotScale = new Vector2(0.52f, 0.52f);

    private ScanModeState _currentState = ScanModeState.ChatIdle;
    private Coroutine _activeScanCoroutine;
    private bool _isScanning;
    private bool _scanAwarded;
    private int _activeRequestId;
    private bool _listenersBound;

    private bool _isMascotSpawned;
    private bool _groundConfirmed;
    private bool _autoSpawnedOnce;
    private bool _userManuallyUnspawned;
    private float _groundStableTimer;

    // Lifecycle
    private void Awake()
    {
        if (chatController == null) chatController = FindObjectOfType<GeminiRagChatController>();
        if (hudController == null) hudController = FindObjectOfType<ArHudController>();
        if (mascotBubble == null) mascotBubble = FindObjectOfType<MascotBubble>();
        if (vuforiaMascotAnchor == null) vuforiaMascotAnchor = FindObjectOfType<VuforiaMascotAnchor>();
        if (mascotSlotObject == null && mascotSlotRect != null) mascotSlotObject = mascotSlotRect.gameObject;

        if (spawnToggleLabel == null && spawnToggleButton != null)
            spawnToggleLabel = spawnToggleButton.GetComponentInChildren<TMP_Text>(true);
        if (modeToggleLabel == null && modeToggleButton != null)
            modeToggleLabel = modeToggleButton.GetComponentInChildren<TMP_Text>(true);

        // Wajib kosong saat start
        ForceHideMascotAtStart();
    }

    private void OnEnable()
    {
        BindListeners();
        if (!_isScanning)
        {
            ApplyModeState(ScanModeState.ChatIdle);
        }
        RefreshButtonLabels();
    }

    private void OnDisable()
    {
        UnbindListeners();
        CancelActiveRequest();
    }

    private void OnDestroy()
    {
        UnbindListeners();
        CancelActiveRequest();
    }

    private void Update()
    {
        EvaluateGroundAutoSpawn();
    }

    // ListenerBinding
    private void BindListeners()
    {
        if (_listenersBound) return;
        if (modeToggleButton != null) modeToggleButton.onClick.AddListener(OnModeToggleClicked);
        if (scanButton != null) scanButton.onClick.AddListener(OnScanButtonClicked);
        if (cancelFramingButton != null) cancelFramingButton.onClick.AddListener(CancelFramingToChat);
        if (spawnToggleButton != null) spawnToggleButton.onClick.AddListener(OnSpawnToggleClicked);
        _listenersBound = true;
    }

    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        if (modeToggleButton != null) modeToggleButton.onClick.RemoveListener(OnModeToggleClicked);
        if (scanButton != null) scanButton.onClick.RemoveListener(OnScanButtonClicked);
        if (cancelFramingButton != null) cancelFramingButton.onClick.RemoveListener(CancelFramingToChat);
        if (spawnToggleButton != null) spawnToggleButton.onClick.RemoveListener(OnSpawnToggleClicked);
        _listenersBound = false;
    }

    // GroundAndSpawn
    private void ForceHideMascotAtStart()
    {
        _isMascotSpawned = false;
        _groundConfirmed = false;
        _autoSpawnedOnce = false;
        _groundStableTimer = 0f;

        ApplyMascotVisibility(false, false, false);
        if (mascotBubble != null) mascotBubble.Hide();
    }

    // Panggil dari hook PlaneFinder / ContentPositioningBehaviour saat ground valid terdeteksi
    public void NotifyGroundDetected(Vector3 worldPos, Quaternion worldRot)
    {
        _groundConfirmed = true;
        if (vuforiaGroundStage != null)
        {
            vuforiaGroundStage.position = worldPos;
            vuforiaGroundStage.rotation = worldRot;
        }
        if (arMascotRoot != null)
        {
            arMascotRoot.transform.SetPositionAndRotation(worldPos, worldRot);
        }
    }

    public void NotifyGroundLost()
    {
        _groundConfirmed = false;
        _groundStableTimer = 0f;
    }

    public void OnContentPlaced(GameObject placedContent)
    {
        if (placedContent != null && arMascotRoot == null)
        {
            arMascotRoot = placedContent;
        }

        Transform source = vuforiaGroundStage != null
            ? vuforiaGroundStage
            : (placedContent != null ? placedContent.transform : transform);

        NotifyGroundDetected(source.position, source.rotation);
    }

    private void EvaluateGroundAutoSpawn()
    {
        if (_autoSpawnedOnce || _userManuallyUnspawned || _isMascotSpawned || _isScanning) return;

        bool anchorHasContent = vuforiaMascotAnchor != null && vuforiaMascotAnchor.transform.childCount > 0 && vuforiaMascotAnchor.gameObject.activeInHierarchy;
        bool ready = _groundConfirmed || anchorHasContent;

        if (!ready)
        {
            _groundStableTimer = 0f;
            return;
        }

        _groundStableTimer += Time.unscaledDeltaTime;
        if (_groundStableTimer >= 0.35f)
        {
            _autoSpawnedOnce = true;
            ApplyMascotVisibility(true, false, true);
        }
    }

    public void OnSpawnToggleClicked()
    {
        if (_isMascotSpawned)
        {
            _userManuallyUnspawned = true;
            ApplyMascotVisibility(false, false, false);
        }
        else
        {
            _userManuallyUnspawned = false;
            SpawnInFrontOfCamera();
        }
    }

    public void SpawnInFrontOfCamera()
    {
        Camera cam = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        if (cam != null && arMascotRoot != null)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = cam.transform.forward.normalized;

            Vector3 targetPos = cam.transform.position + flatForward * frontSpawnDistance + Vector3.up * frontSpawnVerticalOffset;
            Quaternion targetRot = Quaternion.LookRotation(-flatForward, Vector3.up);
            arMascotRoot.transform.SetPositionAndRotation(targetPos, targetRot);
        }

        ApplyMascotVisibility(true, true, true);
    }

    private void ApplyMascotVisibility(bool visible, bool placeInFront, bool showGreeting)
    {
        _isMascotSpawned = visible;

        if (arMascotRoot != null) arMascotRoot.SetActive(visible);
        if (mascotSlotObject != null) mascotSlotObject.SetActive(visible);

        if (visible && placeInFront && arMascotRoot == null && mascotSlotRect != null)
        {
            mascotSlotRect.anchoredPosition = chatMascotAnchoredPos;
        }

        if (mascotBubble != null)
        {
            if (visible && showGreeting && _currentState == ScanModeState.ChatIdle)
                mascotBubble.ShowMessage("Haloo! Raku siap bantu scan sampah.");
            else if (!visible && !_isScanning)
                mascotBubble.Hide();
        }

        RefreshButtonLabels();
    }

    // ModeState
    public void OnModeToggleClicked()
    {
        if (_isScanning) return;
        ScanModeState next = _currentState == ScanModeState.ChatIdle
            ? ScanModeState.ScanFraming
            : ScanModeState.ChatIdle;
        ApplyModeState(next);
    }

    public void CancelFramingToChat()
    {
        if (_isScanning) CancelActiveRequest();
        ApplyModeState(ScanModeState.ChatIdle);
    }

    public void ApplyModeState(ScanModeState state)
    {
        _currentState = state;
        bool isFraming = _currentState == ScanModeState.ScanFraming;

        if (bottomChatPanel != null) bottomChatPanel.SetActive(!isFraming);
        if (cancelFramingButton != null) cancelFramingButton.gameObject.SetActive(isFraming);
        if (chatController != null) chatController.SetInputEnabled(!isFraming && !_isScanning);

        if (mascotSlotRect != null && _isMascotSpawned)
        {
            mascotSlotRect.anchoredPosition = isFraming ? framingMascotAnchoredPos : chatMascotAnchoredPos;
            mascotSlotRect.localScale = new Vector3(
                isFraming ? framingMascotScale.x : chatMascotScale.x,
                isFraming ? framingMascotScale.y : chatMascotScale.y,
                1f);
        }

        if (isFraming && hideBubbleDuringFraming && !_isScanning && mascotBubble != null)
        {
            mascotBubble.Hide();
        }

        if (hudController != null)
        {
            hudController.SetStatus(isFraming ? "Framing Scan" : "RAG Siap");
        }

        RefreshButtonLabels();
    }

    private void RefreshButtonLabels()
    {
        if (spawnToggleLabel != null)
            spawnToggleLabel.text = _isMascotSpawned ? "Unspawn" : "Spawn Maskot";

        if (modeToggleLabel != null)
            modeToggleLabel.text = _currentState == ScanModeState.ScanFraming ? "Ke Chat" : "Framing";
    }

    // ScanAction
    public void OnScanButtonClicked()
    {
        if (_isScanning) return;

        if (_currentState != ScanModeState.ScanFraming)
        {
            ApplyModeState(ScanModeState.ScanFraming);
        }

        _activeRequestId++;
        _activeScanCoroutine = StartCoroutine(CaptureAndScanRoutine(_activeRequestId));
    }

    private void CancelActiveRequest()
    {
        _activeRequestId++;
        if (_activeScanCoroutine != null)
        {
            StopCoroutine(_activeScanCoroutine);
            _activeScanCoroutine = null;
        }
        _isScanning = false;
        SetControlsInteractable(true);
    }

    private IEnumerator CaptureAndScanRoutine(int requestId)
    {
        _isScanning = true;
        _scanAwarded = false;
        SetControlsInteractable(false);
        if (chatController != null) chatController.SetInputEnabled(false);

        string resolvedKey = ResolveApiKey();
        if (string.IsNullOrEmpty(resolvedKey))
        {
            if (requestId == _activeRequestId)
                ShowBubbleFallback("API Key belum diatur di Inspector atau GEMINI_API_KEY.", "Coba Lagi");
            FinishScan(requestId, false);
            yield break;
        }

        ShowBubbleMessage("Arahkan kamera ke sampah...");
        if (hudController != null) hudController.SetStatus("Ambil Frame...");
        yield return new WaitForEndOfFrame();

        if (requestId != _activeRequestId) yield break;

        byte[] jpegBytes = CaptureCameraJpeg();
        if (jpegBytes == null || jpegBytes.Length == 0)
        {
            ShowBubbleFallback("Gagal mengambil foto kamera. Coba lagi.", "Coba Lagi");
            FinishScan(requestId, false);
            yield break;
        }

        ShowBubbleMessage("Memindai sampah...");
        if (hudController != null) hudController.SetStatus("Memproses...");
        yield return SendVisionRequestRoutine(requestId, jpegBytes, resolvedKey);
    }

    // CameraCapture
    private byte[] CaptureCameraJpeg()
    {
        Camera cam = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        if (cam == null) return null;

        int srcW = Mathf.Max(1, Screen.width);
        int srcH = Mathf.Max(1, Screen.height);
        int maxDim = Mathf.Max(64, maxCaptureDimension);
        float scale = Mathf.Min(1f, maxDim / (float)Mathf.Max(srcW, srcH));
        int targetW = Mathf.Max(1, Mathf.RoundToInt(srcW * scale));
        int targetH = Mathf.Max(1, Mathf.RoundToInt(srcH * scale));

        RenderTexture rt = RenderTexture.GetTemporary(targetW, targetH, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevRt = cam.targetTexture;
        Texture2D tex = new Texture2D(targetW, targetH, TextureFormat.RGB24, false);

        try
        {
            // TODO: Jika ARCamera Vuforia di Android tidak merender feed kamera ke RenderTexture,
            // ganti sumber ke frame buffer Vuforia camera hook.
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, targetW, targetH), 0, 0);
            tex.Apply();
            return tex.EncodeToJPG(jpegQuality);
        }
        finally
        {
            cam.targetTexture = prevRt;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(tex);
        }
    }

    // GeminiRequest
    private IEnumerator SendVisionRequestRoutine(int requestId, byte[] jpegBytes, string resolvedKey)
    {
        string base64Image = Convert.ToBase64String(jpegBytes);
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{modelName}:generateContent?key={resolvedKey}";

        string bodyJson =
            "{" +
            $"\"systemInstruction\":{{\"parts\":[{{\"text\":\"{EscapeJson(BuildSystemInstruction())}\"}}]}}," +
            "\"contents\":[{" +
            "\"parts\":[" +
            $"{{\"text\":\"{EscapeJson(BuildCampusRagPrompt())}\"}}," +
            $"{{\"inline_data\":{{\"mime_type\":\"image/jpeg\",\"data\":\"{base64Image}\"}}}}" +
            "]}]," +
            $"\"generationConfig\":{{\"maxOutputTokens\":{Mathf.Max(32, maxOutputTokens)},\"temperature\":0.2}}" +
            "}";

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(bodyJson));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = Mathf.Max(5, requestTimeoutSeconds);

            yield return req.SendWebRequest();
            if (requestId != _activeRequestId) yield break;

            if (req.result == UnityWebRequest.Result.Success)
            {
                string reply = ExtractReplyText(req.downloadHandler.text);
                if (string.IsNullOrWhiteSpace(reply))
                {
                    ShowBubbleFallback("Objek belum terbaca jelas. Dekatkan sampah lalu scan ulang.", "Coba Lagi");
                    FinishScan(requestId, false);
                    yield break;
                }

                ShowBubbleMessage(reply);
                TryAwardScanPointsOnce();
                if (hudController != null) hudController.SetStatus("RAG Siap");
                FinishScan(requestId, true);
            }
            else
            {
                long code = req.responseCode;
                string snippet = Truncate(req.downloadHandler != null ? req.downloadHandler.text : string.Empty, 240);
                Debug.LogWarning($"[WasteScanController] HTTP {code} ({req.result}): {req.error} | {snippet}");
                ShowBubbleFallback(BuildHttpErrorMessage(code), code == 0 ? "Timeout" : $"Error {code}");
                FinishScan(requestId, false);
            }
        }
    }

    // PointsGuard
    private void TryAwardScanPointsOnce()
    {
        if (_scanAwarded) return;
        _scanAwarded = true;

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        if (pm != null && scanPointsReward > 0) pm.AwardScanPoints(scanPointsReward);
        if (hudController != null) hudController.RefreshPoints();
    }

    // PromptAndParsing
    private static string BuildSystemInstruction()
    {
        return "Kamu adalah Raku, maskot edukasi pilah sampah kampus. Prioritaskan bukti visual foto dan aturan pilah kampus " +
               "(Organik, Anorganik, B3; perhatikan kontaminasi seperti cup kopi & kardus berminyak). " +
               "Gunakan label baseline (sampah-B3, sampah-Elektronik, sampah-anorganik, sampah-organik) hanya sebagai acuan istilah.";
    }

    private static string BuildCampusRagPrompt()
    {
        return "Klasifikasikan sampah di foto. Perhatikan kasus ambigu seperti cup kopi berlapis plastik & kardus berminyak (rawan kontaminasi). " +
               "Balas 1 baris ringkas: [Nama sampah] - [Organik/Anorganik/B3]. [1 kalimat alasan singkat]";
    }

    private static string ExtractReplyText(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return string.Empty;
        GeminiResponse parsed;
        try { parsed = JsonUtility.FromJson<GeminiResponse>(json); }
        catch { return string.Empty; }

        if (parsed == null || parsed.candidates == null || parsed.candidates.Length == 0) return string.Empty;
        Content content = parsed.candidates[0].content;
        if (content == null || content.parts == null || content.parts.Length == 0) return string.Empty;

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < content.parts.Length; i++)
        {
            string t = content.parts[i].text;
            if (string.IsNullOrWhiteSpace(t)) continue;
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(t.Trim());
        }
        return sb.ToString().Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
    }

    private static string BuildHttpErrorMessage(long responseCode)
    {
        if (responseCode == 0) return "Koneksi timeout. Periksa jaringan lalu coba lagi.";
        if (responseCode == 400) return "Permintaan scan tidak valid. Coba ulangi.";
        if (responseCode == 401 || responseCode == 403) return "API Key ditolak. Periksa konfigurasi key.";
        if (responseCode == 404) return "Model scan tidak tersedia. Cek nama model.";
        if (responseCode == 429) return "Batas kuota scan tercapai. Tunggu sebentar.";
        if (responseCode >= 500) return "Server sedang sibuk. Coba scan ulang.";
        return "Scan gagal diproses. Coba lagi.";
    }

    // UIHelpers
    private void FinishScan(int requestId, bool succeeded)
    {
        if (requestId != _activeRequestId) return;
        _isScanning = false;
        _activeScanCoroutine = null;
        SetControlsInteractable(true);

        if (succeeded && autoReturnToChatAfterResult)
            StartCoroutine(ReturnToChatAfterDelay(requestId));
        else if (chatController != null)
            chatController.SetInputEnabled(_currentState == ScanModeState.ChatIdle);
    }

    private IEnumerator ReturnToChatAfterDelay(int requestId)
    {
        if (returnToChatDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(returnToChatDelaySeconds);
        if (requestId != _activeRequestId || _isScanning) yield break;
        ApplyModeState(ScanModeState.ChatIdle);
    }

    private void SetControlsInteractable(bool interactable)
    {
        if (scanButton != null) scanButton.interactable = interactable;
        if (modeToggleButton != null) modeToggleButton.interactable = interactable;
        if (spawnToggleButton != null) spawnToggleButton.interactable = interactable;
    }

    private void ShowBubbleFallback(string message, string hudStatus)
    {
        ShowBubbleMessage(message);
        if (hudController != null) hudController.SetStatus(hudStatus);
    }

    private void ShowBubbleMessage(string message)
    {
        if (mascotBubble != null) mascotBubble.ShowMessage(message);
    }

    private string ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(apiKey)) return apiKey.Trim();
        if (chatController != null && !string.IsNullOrWhiteSpace(chatController.ApiKey))
            return chatController.ApiKey.Trim();
        string envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        return string.IsNullOrWhiteSpace(envKey) ? string.Empty : envKey.Trim();
    }

    private static string Truncate(string s, int maxLen) =>
        string.IsNullOrEmpty(s) || s.Length <= maxLen ? s : s.Substring(0, maxLen) + "...";

    private static string EscapeJson(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
}

