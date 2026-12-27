using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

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
        public GeminiError error;
    }

    [Serializable]
    private class GeminiError
    {
        public int code;
        public string message;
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
    [SerializeField] private int maxOutputTokens = 140;
    [SerializeField] private int requestTimeoutSeconds = 18;
    [SerializeField, Range(30, 90)] private int jpegQuality = 70;
    [SerializeField] private int maxCaptureDimension = 768;

    [Header("Spawn & Raku Scale Config")]
    [SerializeField] private float frontSpawnDistance = 1.25f;
    [SerializeField] private float frontSpawnVerticalOffset = -0.22f;
    [SerializeField] private float arRakuScaleMultiplier = 2.2f;
    [SerializeField] private float scanUiRakuScaleMultiplier = 12f;

    [Header("Bubble Follow Head (Mode Chat)")]
    [SerializeField] private float headHeightFactor = 0.78f;
    [SerializeField] private Vector2 chatBubbleFollowOffset = new Vector2(0f, 18f);

    [Header("Top-Right Mode Ball Switch")]
    [SerializeField] private Button modeSwitchButton;
    [SerializeField] private RectTransform switchBallRect;
    [SerializeField] private TMP_Text switchLabelText;
    [SerializeField] private Image switchTrackImage;
    [SerializeField] private Vector2 ballLeftPos = new Vector2(-62f, 0f);
    [SerializeField] private Vector2 ballRightPos = new Vector2(62f, 0f);
    [SerializeField] private Color switchChatColor = new Color(0.408f, 0.596f, 0.224f, 1f);
    [SerializeField] private Color switchScanColor = new Color(0.184f, 0.353f, 0.212f, 1f);

    [Header("Vuforia & AR Camera Canvas")]
    [SerializeField] private Canvas hudCanvas;
    [SerializeField] private Camera arCamera;
    [SerializeField] private float canvasPlaneDistance = 1.5f;
    [SerializeField] private Transform vuforiaGroundStage;
    [SerializeField] private VuforiaMascotAnchor vuforiaMascotAnchor;
    [SerializeField] private GameObject arMascotRoot;

    [Header("Mascot & Bubble Layout")]
    [SerializeField] private GameObject mascotSlotObject;
    [SerializeField] private RectTransform mascotSlotRect;
    [SerializeField] private RectTransform bubblePanelRect;
    [SerializeField] private MascotBubble mascotBubble;

    [SerializeField] private Vector2 chatBubblePos = new Vector2(0f, 240f);
    [SerializeField] private Vector2 chatBubbleSize = new Vector2(780f, 210f);

    [SerializeField] private Vector2 scanMascotPos = new Vector2(-330f, -540f);
    [SerializeField] private Vector2 scanMascotScale = new Vector2(1f, 1f);
    [SerializeField] private Vector2 scanBubblePos = new Vector2(140f, -510f);
    [SerializeField] private Vector2 scanBubbleSize = new Vector2(600f, 190f);

    [Header("Action Buttons & Panels")]
    [SerializeField] private Button scanButton;
    [SerializeField] private Button spawnToggleButton;
    [SerializeField] private TMP_Text spawnToggleLabel;
    [SerializeField] private GameObject bottomChatPanel;
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private GeminiRagChatController chatController;
    [SerializeField] private ArHudController hudController;

    private ScanModeState _currentState = ScanModeState.ChatIdle;
    private Coroutine _activeScanCoroutine;
    private bool _isScanning;
    private bool _scanAwarded;
    private int _activeRequestId;
    private bool _listenersBound;

    private bool _isArMascotSpawned;
    private bool _groundConfirmed;
    private bool _autoSpawnedOnce;
    private bool _userManuallyUnspawned;
    private float _groundStableTimer;

    private MascotAnimationController _activeMascotAnim;
    public MascotAnimationController ActiveMascotAnim => _activeMascotAnim;

    // Lifecycle
    private void Awake()
    {
        if (hudCanvas == null) hudCanvas = GetComponentInParent<Canvas>();
        if (arCamera == null) arCamera = FindVuforiaCamera();
        if (chatController == null) chatController = FindObjectOfType<GeminiRagChatController>();
        if (hudController == null) hudController = FindObjectOfType<ArHudController>();
        if (mascotBubble == null) mascotBubble = FindObjectOfType<MascotBubble>();
        if (vuforiaMascotAnchor == null) vuforiaMascotAnchor = FindObjectOfType<VuforiaMascotAnchor>();
        if (mascotSlotObject == null && mascotSlotRect != null) mascotSlotObject = mascotSlotRect.gameObject;
        if (spawnToggleLabel == null && spawnToggleButton != null)
            spawnToggleLabel = spawnToggleButton.GetComponentInChildren<TMP_Text>(true);

        SyncCanvasToArCamera();
        ResetAllToCleanStart();
        StyleScanButton();
    }

    private void OnEnable()
    {
        BindListeners();
        SyncCanvasToArCamera();
        ApplyModeState(_currentState, false);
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
        AnimateSwitchBall();
    }

    private void LateUpdate()
    {
        UpdateChatBubbleFollowMascot();
    }

    // ListenerBinding
    private void BindListeners()
    {
        if (_listenersBound) return;
        if (modeSwitchButton != null) modeSwitchButton.onClick.AddListener(ToggleMode);
        if (scanButton != null) scanButton.onClick.AddListener(OnScanButtonClicked);
        if (spawnToggleButton != null) spawnToggleButton.onClick.AddListener(OnSpawnToggleClicked);
        _listenersBound = true;
    }

    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        if (modeSwitchButton != null) modeSwitchButton.onClick.RemoveListener(ToggleMode);
        if (scanButton != null) scanButton.onClick.RemoveListener(OnScanButtonClicked);
        if (spawnToggleButton != null) spawnToggleButton.onClick.RemoveListener(OnSpawnToggleClicked);
        _listenersBound = false;
    }

    // StyleScanButton
    private void StyleScanButton()
    {
        if (scanButton == null) return;

        RectTransform rt = scanButton.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.sizeDelta = new Vector2(360f, 108f);
            rt.anchoredPosition = new Vector2(0f, 118f);
        }

        // Hapus ScanHalo lama jika sempat terpasang agar tidak menutupi warna hijau tombol
        Transform oldHalo = scanButton.transform.Find("ScanHalo");
        if (oldHalo != null) Destroy(oldHalo.gameObject);

        Image bg = scanButton.GetComponent<Image>();
        if (bg != null)
        {
            bg.color = new Color(0.086f, 0.639f, 0.290f, 1f); // Emerald #16A34A
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 64f / 108f;
        }

        Transform borderTr = scanButton.transform.Find("Border");
        if (borderTr != null)
        {
            Image borderImg = borderTr.GetComponent<Image>();
            if (borderImg != null) borderImg.color = Color.white;
        }

        TMP_Text lbl = scanButton.GetComponentInChildren<TMP_Text>(true);
        if (lbl != null)
        {
            lbl.text = "Mulai Scan";
            lbl.fontSize = 32f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = Color.white;
        }
    }

    // BubbleFollowHead
    private void UpdateChatBubbleFollowMascot()
    {
        if (_currentState != ScanModeState.ChatIdle || !_isArMascotSpawned) return;
        if (arMascotRoot == null || !arMascotRoot.activeInHierarchy) return;
        if (bubblePanelRect == null || !bubblePanelRect.gameObject.activeInHierarchy) return;

        Camera cam = arCamera != null ? arCamera : FindVuforiaCamera();
        if (cam == null) return;

        Transform placeholder = arMascotRoot.transform.Find("MascotPlaceholder") ?? arMascotRoot.transform;
        Vector3 headWorldPos = placeholder.position + Vector3.up * (headHeightFactor * placeholder.lossyScale.y);
        Vector3 screenPos = cam.WorldToScreenPoint(headWorldPos);
        if (screenPos.z <= 0.05f) return;

        RectTransform parentRect = bubblePanelRect.parent as RectTransform;
        if (parentRect == null) return;

        Camera uiCam = (hudCanvas != null && hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? hudCanvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, uiCam, out Vector2 localPoint))
            return;

        float halfW = parentRect.rect.width * 0.5f - (bubblePanelRect.rect.width * 0.5f + 24f);
        float halfBubbleH = bubblePanelRect.rect.height * 0.5f;
        float minY = -parentRect.rect.height * 0.5f + 340f;
        float maxY = parentRect.rect.height * 0.5f - 260f;

        float clampedX = Mathf.Clamp(localPoint.x + chatBubbleFollowOffset.x, -Mathf.Max(0f, halfW), Mathf.Max(0f, halfW));
        float clampedY = Mathf.Clamp(localPoint.y + halfBubbleH + chatBubbleFollowOffset.y, minY, maxY);
        bubblePanelRect.anchoredPosition = new Vector2(clampedX, clampedY);
    }

    // CameraCanvasSync
    private void SyncCanvasToArCamera()
    {
        if (hudCanvas == null) return;
        Camera cam = arCamera != null ? arCamera : FindVuforiaCamera();
        if (cam == null) return;

        arCamera = cam;
        hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        if (hudCanvas.worldCamera == null)
        {
            hudCanvas.worldCamera = cam;
            hudCanvas.planeDistance = Mathf.Max(0.5f, canvasPlaneDistance);
        }
    }

    private static Camera FindVuforiaCamera()
    {
        GameObject arCamObj = GameObject.Find("ARCamera") ?? GameObject.Find("AR Camera");
        if (arCamObj != null)
        {
            Camera c = arCamObj.GetComponent<Camera>();
            if (c != null) return c;
        }
        return Camera.main ?? FindObjectOfType<Camera>();
    }

    // GroundAndSpawn
    private void ResetAllToCleanStart()
    {
        _currentState = ScanModeState.ChatIdle;
        _isArMascotSpawned = false;
        _groundConfirmed = false;
        _autoSpawnedOnce = false;
        _userManuallyUnspawned = false;
        _groundStableTimer = 0f;

        if (arMascotRoot != null) arMascotRoot.SetActive(false);
        if (mascotSlotObject != null) mascotSlotObject.SetActive(false);
        if (mascotBubble != null) mascotBubble.Hide();
        RefreshSpawnLabel();
        RefreshSwitchVisual();
    }

    public void OnContentPlaced(GameObject placedContent)
    {
        if (placedContent != null && arMascotRoot == null) arMascotRoot = placedContent;
        Transform source = vuforiaGroundStage != null
            ? vuforiaGroundStage
            : (placedContent != null ? placedContent.transform : transform);
        NotifyGroundDetected(source.position, source.rotation);
    }

    public void NotifyGroundDetected(Vector3 worldPos, Quaternion worldRot)
    {
        _groundConfirmed = true;
        if (vuforiaGroundStage != null) vuforiaGroundStage.SetPositionAndRotation(worldPos, worldRot);
        if (arMascotRoot != null)
        {
            if (vuforiaGroundStage != null) arMascotRoot.transform.SetParent(vuforiaGroundStage, true);
            arMascotRoot.transform.SetPositionAndRotation(worldPos, worldRot);
            ForceEnableRenderers(arMascotRoot);
        }
    }

    public void NotifyGroundLost()
    {
        _groundConfirmed = false;
        _groundStableTimer = 0f;
    }

    private void EvaluateGroundAutoSpawn()
    {
        if (_currentState != ScanModeState.ChatIdle) return;
        if (_autoSpawnedOnce || _userManuallyUnspawned || _isArMascotSpawned || _isScanning) return;

        bool anchorReady = vuforiaMascotAnchor != null && vuforiaMascotAnchor.transform.childCount > 0 && vuforiaMascotAnchor.gameObject.activeInHierarchy;
        if (!_groundConfirmed && !anchorReady)
        {
            _groundStableTimer = 0f;
            return;
        }

        _groundStableTimer += Time.unscaledDeltaTime;
        if (_groundStableTimer >= 0.35f)
        {
            _autoSpawnedOnce = true;
            _isArMascotSpawned = true;
            ApplyModeState(ScanModeState.ChatIdle, true);
        }
    }

    public void OnSpawnToggleClicked()
    {
        if (_currentState != ScanModeState.ChatIdle) return;

        if (_isArMascotSpawned)
        {
            _userManuallyUnspawned = true;
            _isArMascotSpawned = false;
            ApplyModeState(ScanModeState.ChatIdle, false);
        }
        else
        {
            _userManuallyUnspawned = false;
            SpawnInFrontOfCamera();
        }
    }

    public void EnsureSpawnedForChat()
    {
        if (_isArMascotSpawned) return;
        _userManuallyUnspawned = false;
        SpawnInFrontOfCamera();
    }

    public void SpawnInFrontOfCamera()
    {
        Camera cam = arCamera != null ? arCamera : FindVuforiaCamera();
        if (cam != null && arMascotRoot != null)
        {
            arMascotRoot.transform.SetParent(null, true);
            Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = cam.transform.forward.normalized;

            Vector3 targetPos = cam.transform.position + flatForward * frontSpawnDistance + Vector3.up * frontSpawnVerticalOffset;
            Quaternion targetRot = Quaternion.LookRotation(-flatForward, Vector3.up);
            arMascotRoot.transform.SetPositionAndRotation(targetPos, targetRot);
            ForceEnableRenderers(arMascotRoot);
            arMascotRoot.SendMessage("ResetTransform", SendMessageOptions.DontRequireReceiver);
        }

        _isArMascotSpawned = true;
        ApplyModeState(ScanModeState.ChatIdle, true);
    }

    private static void ForceEnableRenderers(GameObject root)
    {
        if (root == null) return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = true;
    }

    private void EnsureRakuAttached(GameObject container, bool isUiSlot)
    {
        if (container == null) return;
        Transform placeholder = container.transform.Find("MascotPlaceholder") ?? container.transform;
        bool wasNew = placeholder.Find("MascotModel") == null;

        MascotAnimationController anim = MascotModelAttacher.Attach(placeholder.gameObject);
        if (anim != null) _activeMascotAnim = anim;

        if (wasNew)
        {
            Transform model = placeholder.Find("MascotModel");
            if (model != null)
            {
                float mult = isUiSlot ? scanUiRakuScaleMultiplier : arRakuScaleMultiplier;
                model.localScale *= Mathf.Max(0.1f, mult);
                if (isUiSlot)
                {
                    placeholder.localPosition = new Vector3(0f, -110f, -120f);
                    placeholder.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }
        }
    }

    // ModeState
    public void ToggleMode()
    {
        if (_isScanning) return;
        ScanModeState next = _currentState == ScanModeState.ChatIdle ? ScanModeState.ScanFraming : ScanModeState.ChatIdle;
        ApplyModeState(next, true);
    }

    public void ApplyModeState(ScanModeState state, bool showGreetingIfVisible)
    {
        _currentState = state;
        bool isScan = _currentState == ScanModeState.ScanFraming;

        if (bottomChatPanel != null) bottomChatPanel.SetActive(!isScan);
        if (spawnToggleButton != null) spawnToggleButton.gameObject.SetActive(!isScan);
        if (scanButton != null) scanButton.gameObject.SetActive(isScan);
        if (chatController != null) chatController.SetInputEnabled(!isScan && !_isScanning);

        if (isScan)
        {
            if (arMascotRoot != null) arMascotRoot.SetActive(false);
            if (vuforiaMascotAnchor != null) vuforiaMascotAnchor.gameObject.SetActive(_isArMascotSpawned);

            if (mascotSlotObject != null)
            {
                mascotSlotObject.SetActive(true);
                ForceEnableRenderers(mascotSlotObject);
                EnsureRakuAttached(mascotSlotObject, true);
            }
            if (mascotSlotRect != null)
            {
                mascotSlotRect.anchoredPosition = scanMascotPos;
                mascotSlotRect.localScale = new Vector3(scanMascotScale.x, scanMascotScale.y, 1f);
            }
            if (bubblePanelRect != null)
            {
                bubblePanelRect.anchoredPosition = scanBubblePos;
                bubblePanelRect.sizeDelta = scanBubbleSize;
            }
            if (mascotBubble != null && !_isScanning)
            {
                if (showGreetingIfVisible) mascotBubble.ShowMessage("Arahkan kamera ke sampah lalu klik Mulai Scan.");
                else mascotBubble.SetVisible(true);
            }
        }
        else
        {
            if (mascotSlotObject != null) mascotSlotObject.SetActive(false);

            if (arMascotRoot != null)
            {
                arMascotRoot.SetActive(_isArMascotSpawned);
                if (_isArMascotSpawned)
                {
                    ForceEnableRenderers(arMascotRoot);
                    EnsureRakuAttached(arMascotRoot, false);
                }
            }
            if (bubblePanelRect != null)
            {
                bubblePanelRect.anchoredPosition = chatBubblePos;
                bubblePanelRect.sizeDelta = chatBubbleSize;
            }
            if (mascotBubble != null)
            {
                if (_isArMascotSpawned)
                {
                    if (showGreetingIfVisible) mascotBubble.ShowMessage("Halo! Aku Raku.");
                }
                else
                {
                    mascotBubble.Hide();
                }
            }
        }

        if (hudController != null)
            hudController.SetStatus(isScan ? "Mode Scan" : "RAG Siap");

        RefreshSwitchVisual();
        RefreshSpawnLabel();
    }

    private void AnimateSwitchBall()
    {
        if (switchBallRect == null) return;
        Vector2 target = _currentState == ScanModeState.ScanFraming ? ballRightPos : ballLeftPos;
        float t = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
        switchBallRect.anchoredPosition = Vector2.Lerp(switchBallRect.anchoredPosition, target, t);
    }

    private void RefreshSwitchVisual()
    {
        bool isScan = _currentState == ScanModeState.ScanFraming;
        if (switchLabelText != null)
        {
            switchLabelText.text = isScan ? "Scan" : "Chat";
            switchLabelText.alignment = isScan
                ? TextAlignmentOptions.MidlineLeft
                : TextAlignmentOptions.MidlineRight;

            RectTransform lr = switchLabelText.rectTransform;
            lr.offsetMin = new Vector2(isScan ? 28f : 72f, 0f);
            lr.offsetMax = new Vector2(isScan ? -72f : -28f, 0f);
        }
        if (switchTrackImage != null)
            switchTrackImage.color = isScan ? switchScanColor : switchChatColor;
    }

    private void RefreshSpawnLabel()
    {
        if (spawnToggleLabel != null)
            spawnToggleLabel.text = _isArMascotSpawned ? "Sembunyikan" : "Spawn Maskot";
    }

    // ScanAction
    public void OnScanButtonClicked()
    {
        if (_isScanning) return;
        if (_currentState != ScanModeState.ScanFraming) ApplyModeState(ScanModeState.ScanFraming, false);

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
            FinishScan(requestId);
            yield break;
        }

        if (_activeMascotAnim != null)
            _activeMascotAnim.SetState(MascotAnimationController.State.Listen);

        ShowBubbleMessage("Arahkan kamera ke sampah...");
        if (hudController != null) hudController.SetStatus("Ambil Frame...");
        yield return new WaitForEndOfFrame();
        if (requestId != _activeRequestId) yield break;

        byte[] jpegBytes = CaptureCameraJpeg();
        if (jpegBytes == null || jpegBytes.Length == 0)
        {
            ShowBubbleFallback("Gagal mengambil foto kamera. Coba lagi.", "Coba Lagi");
            FinishScan(requestId);
            yield break;
        }

        ShowBubbleMessage("Memindai sampah...");
        if (hudController != null) hudController.SetStatus("Memproses...");
        yield return SendVisionRequestRoutine(requestId, jpegBytes, resolvedKey);
    }

    // CameraCapture
    private byte[] CaptureCameraJpeg()
    {
        Camera cam = arCamera != null ? arCamera : FindVuforiaCamera();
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
        string resolvedModel = string.IsNullOrWhiteSpace(modelName) ? "gemini-3.5-flash-lite" : modelName.Trim();
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{resolvedModel}:generateContent?key={UnityWebRequest.EscapeURL(resolvedKey)}";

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

        string finalMessage = "Objek belum terbaca jelas. Dekatkan sampah lalu scan ulang.";
        string finalStatus = "Mode Scan";
        bool succeeded = false;

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(bodyJson));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = Mathf.Clamp(requestTimeoutSeconds, 5, 60);

            yield return req.SendWebRequest();
            if (requestId != _activeRequestId) yield break;

            string rawBody = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;

            if (req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300)
            {
                string cleanReply = MascotBubble.SanitizePlainText(ExtractReplyText(rawBody, out string apiError));
                if (!string.IsNullOrWhiteSpace(cleanReply))
                {
                    finalMessage = cleanReply;
                    finalStatus = "Mode Scan";
                    succeeded = true;
                }
                else if (!string.IsNullOrWhiteSpace(apiError))
                {
                    Debug.LogWarning($"[WasteScanController] API error: {apiError}");
                    finalMessage = "Respons model bermasalah. Cek nama model di Inspector.";
                    finalStatus = "Error API";
                }
            }
            else
            {
                long code = req.responseCode;
                Debug.LogWarning($"[WasteScanController] HTTP {code} ({req.result}): {req.error} | {Truncate(rawBody, 240)}");
                finalMessage = BuildHttpErrorMessage(code);
                finalStatus = code == 0 ? "Timeout" : $"Error {code}";
            }
        }

        try
        {
            ShowBubbleMessage(finalMessage);
            if (_activeMascotAnim != null)
            {
                float talkSec = Mathf.Clamp(finalMessage.Length * 0.06f, 2.5f, 8f);
                _activeMascotAnim.TalkFor(talkSec);
            }
            if (hudController != null) hudController.SetStatus(finalStatus);
            if (succeeded) TryAwardScanPointsOnce();
        }
        finally
        {
            FinishScan(requestId);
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
    private static string BuildSystemInstruction() =>
        "Asisten pilah sampah kampus bernama Raku. Balas teks polos Bahasa Indonesia saja tanpa markdown, tanpa tanda bintang, dan tanpa emoji atau emotikon. " +
        "Gunakan label baseline (sampah-B3, sampah-Elektronik, sampah-anorganik, sampah-organik) hanya sebagai acuan istilah.";

    private static string BuildCampusRagPrompt() =>
        "Klasifikasikan sampah di foto. Perhatikan kontaminasi seperti cup kopi berlapis plastik dan kardus berminyak. " +
        "Balas 1 baris ringkas: [Nama sampah] - [Organik/Anorganik/B3]. [1 kalimat alasan singkat]";

    private static string ExtractReplyText(string json, out string apiError)
    {
        apiError = string.Empty;
        if (string.IsNullOrWhiteSpace(json)) return string.Empty;
        GeminiResponse parsed;
        try { parsed = JsonUtility.FromJson<GeminiResponse>(json); }
        catch { return string.Empty; }

        if (parsed == null) return string.Empty;
        if (parsed.error != null && !string.IsNullOrWhiteSpace(parsed.error.message))
            apiError = $"{parsed.error.code}: {parsed.error.message}";

        if (parsed.candidates == null || parsed.candidates.Length == 0) return string.Empty;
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
        return sb.ToString().Trim();
    }

    private static string BuildHttpErrorMessage(long code)
    {
        if (code == 0) return "Koneksi timeout. Periksa jaringan lalu coba lagi.";
        if (code == 400) return "Permintaan scan tidak valid. Coba ulangi.";
        if (code == 401 || code == 403) return "API Key ditolak. Periksa konfigurasi key.";
        if (code == 404) return "Model scan tidak tersedia. Cek nama model.";
        if (code == 429) return "Batas kuota scan tercapai. Tunggu sebentar.";
        if (code >= 500) return "Server sedang sibuk. Coba scan ulang.";
        return "Scan gagal diproses. Coba lagi.";
    }

    // UIHelpers
    private void FinishScan(int requestId)
    {
        if (requestId != _activeRequestId) return;
        _isScanning = false;
        _activeScanCoroutine = null;
        SetControlsInteractable(true);

        if (chatController != null)
            chatController.SetInputEnabled(_currentState == ScanModeState.ChatIdle);
    }

    private void SetControlsInteractable(bool interactable)
    {
        if (scanButton != null) scanButton.interactable = interactable;
        if (modeSwitchButton != null) modeSwitchButton.interactable = interactable;
        if (spawnToggleButton != null) spawnToggleButton.interactable = interactable;
    }

    private void ShowBubbleFallback(string message, string hudStatus)
    {
        ShowBubbleMessage(message);
        if (hudController != null) hudController.SetStatus(hudStatus);
    }

    private void ShowBubbleMessage(string message)
    {
        if (mascotBubble != null) mascotBubble.ShowMessage(MascotBubble.SanitizePlainText(message));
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