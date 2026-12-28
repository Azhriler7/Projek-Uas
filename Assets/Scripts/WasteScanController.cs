using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WasteScanController : MonoBehaviour
{
    public enum ScanModeState
    {
        ChatIdle,
        ScanFraming
    }

    [Header("Gemini Vision Config")]
    [SerializeField] private string modelName = RakuGemini.DefaultModel;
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

    [Header("Bubble Follow Head (Mode Chat)")]
    [SerializeField] private Vector2 chatBubbleFollowOffset = new Vector2(0f, 18f);

    [Header("Chat & Scan")]
    [SerializeField] private Button modeSwitchButton;
    [SerializeField] private RectTransform switchBallRect;
    [SerializeField] private TMP_Text switchLabelText;
    [SerializeField] private Image switchTrackImage;
    private RakuHud _hud;

    [Header("Vuforia & AR Camera Canvas")]
    [SerializeField] private Canvas hudCanvas;
    [SerializeField] private Camera arCamera;
    private RectTransform _safeAreaRoot;
    private Rect _lastSafeArea;
    private Vector2Int _lastResolution;
    private RakuScanPortrait _portrait;
    private RakuArPerformance _performance;
    private Transform _placeholder;
    private bool _playedEntry;
    private bool _hiding;
    private RakuFeedback _effects;
    private float _idleSeconds;
    private int _factIndex;
    private static readonly string[] Facts =
    {
        "Tahukah kamu? Kulit buah dan daun kering bisa diolah jadi kompos.",
        "Pisahkan bagian kardus yang berminyak. Bagian bersihnya masuk tong Anorganik.",
        "Baterai bekas masuk drop box B3 kampus. Jangan campur dengan sampah biasa, ya!"
    };
    [SerializeField] private Transform vuforiaGroundStage;
    [SerializeField] private VuforiaMascotAnchor vuforiaMascotAnchor;
    [SerializeField] private GameObject arMascotRoot;

    [Header("Mascot & Bubble Layout")]
    [SerializeField] private GameObject mascotSlotObject;
    [SerializeField] private RectTransform mascotSlotRect;
    [SerializeField] private RectTransform bubblePanelRect;
    [SerializeField] private MascotBubble mascotBubble;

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
    private bool _needsKey;
    private TMP_Text _scanLabel;
    private int _activeRequestId;
    private bool _listenersBound;

    private bool _isArMascotSpawned;
    public bool InChat => _currentState == ScanModeState.ChatIdle;
    public bool ChatMascotVisible => InChat && _isArMascotSpawned && !_hiding;
    internal bool SettingsOpen => _hud != null && _hud.SettingsOpen;
    public bool ChatEnabled => InChat && !_hiding;
    public bool CanPlaceOnGround => ChatEnabled && !SettingsOpen && !_isScanning && arMascotRoot != null;

    private MascotAnimationController _activeMascotAnim;
    public MascotAnimationController ActiveMascotAnim =>
        _activeMascotAnim != null && _activeMascotAnim.isActiveAndEnabled ? _activeMascotAnim : null;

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

        if (hudCanvas != null)
        {
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.worldCamera = null;
            _safeAreaRoot = hudCanvas.transform.Find("SafeAreaRoot") as RectTransform;
        }
        if (arMascotRoot != null)
            _placeholder = arMascotRoot.transform.Find("MascotPlaceholder") ?? arMascotRoot.transform;
        _effects = gameObject.AddComponent<RakuFeedback>();
        ResetAllToCleanStart();
        if (scanButton != null) _scanLabel = scanButton.GetComponentInChildren<TMP_Text>(true);
        if (_safeAreaRoot != null && modeSwitchButton != null && spawnToggleButton != null && scanButton != null)
        {
            _hud = new RakuHud(_safeAreaRoot, modeSwitchButton, spawnToggleButton, scanButton, SelectTab, _effects, RefreshAfterKeyChange);
        }
    }

    private void OnEnable()
    {
        if (Application.platform == RuntimePlatform.Android)
            _performance = new RakuArPerformance(arCamera);
        BindListeners();
        UpdateSafeArea();
        ApplyModeState(_currentState, false);
    }

    private void OnDisable()
    {
        _hud?.CloseSettings();
        if (_hiding) CompleteHide();
        _performance?.Restore();
        _performance = null;
        _portrait?.Hide();
        UnbindListeners();
        CancelActiveRequest();
    }

    private void OnDestroy()
    {
        _portrait?.Dispose();
        UnbindListeners();
        CancelActiveRequest();
    }

    private void Update()
    {
        UpdateSafeArea();
        if (SettingsOpen)
        {
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                _hud.CloseSettings();
            return;
        }
        if (!ChatMascotVisible || ActiveMascotAnim == null || ActiveMascotAnim.Busy ||
            (chatController != null && chatController.IsEngaged))
        {
            _idleSeconds = 0f;
            return;
        }
        _idleSeconds += Time.deltaTime;
        if (_idleSeconds < 75f) return;
        _idleSeconds = 0f;
        ShowBubbleMessage(Facts[_factIndex]);
        _factIndex = (_factIndex + 1) % Facts.Length;
        ActiveMascotAnim.TalkFor(3.5f);
    }

    public bool HandleHeadTap(Vector2 screen) =>
        ChatMascotVisible && ActiveMascotAnim != null && ActiveMascotAnim.HandleHeadTap(arCamera, screen);

    public void FocusInput(bool focus)
    {
        if (ActiveMascotAnim != null) ActiveMascotAnim.SetTyping(focus && ChatMascotVisible);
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

    private void SelectTab(bool scan)
    {
        if (!_isScanning && isActiveAndEnabled && scan == InChat) ToggleMode();
    }

    // BubbleFollowHead
    private void UpdateChatBubbleFollowMascot()
    {
        if (_currentState != ScanModeState.ChatIdle || !_isArMascotSpawned) return;
        if (arMascotRoot == null || !arMascotRoot.activeInHierarchy) return;
        if (bubblePanelRect == null || !bubblePanelRect.gameObject.activeInHierarchy) return;

        Camera cam = arCamera != null ? arCamera : FindVuforiaCamera();
        if (cam == null) return;

        Vector3 fallback = _placeholder.TransformPoint(Vector3.up *
            (MascotModelAttacher.TargetHeightMeters * arRakuScaleMultiplier));
        Vector3 screenPos = ActiveMascotAnim != null
            ? ActiveMascotAnim.BubbleScreenPoint(cam, fallback) : cam.WorldToScreenPoint(fallback);
        if (screenPos.z <= 0.05f) return;

        RectTransform parentRect = bubblePanelRect.parent as RectTransform;
        if (parentRect == null) return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPos, null, out Vector2 localPoint))
            return;

        float halfW = parentRect.rect.width * 0.5f - (bubblePanelRect.rect.width * 0.5f + 24f);
        float halfBubbleH = bubblePanelRect.rect.height * 0.5f;
        float minY = -parentRect.rect.height * 0.5f + 328f + halfBubbleH;
        float maxY = parentRect.rect.height * 0.5f - 184f - halfBubbleH;

        float clampedX = Mathf.Clamp(localPoint.x + chatBubbleFollowOffset.x, -Mathf.Max(0f, halfW), Mathf.Max(0f, halfW));
        float clampedY = Mathf.Clamp(localPoint.y + halfBubbleH + chatBubbleFollowOffset.y, minY, maxY);
        bubblePanelRect.anchoredPosition = new Vector2(clampedX, clampedY);
    }

    private void UpdateSafeArea()
    {
        if (_safeAreaRoot == null) return;
        Rect area = Screen.safeArea;
        Vector2Int resolution = new Vector2Int(Screen.width, Screen.height);
        if (area.width <= 0 || area.height <= 0 || resolution.x <= 0 || resolution.y <= 0) return;
        if (_lastResolution == resolution && _lastSafeArea == area) return;
        _lastResolution = resolution;
        _lastSafeArea = area;
        var scaler = hudCanvas.GetComponent<CanvasScaler>();
        if (scaler != null && resolution.x < resolution.y) scaler.matchWidthOrHeight = 0f;
        _safeAreaRoot.anchorMin = new Vector2(area.xMin / resolution.x, area.yMin / resolution.y);
        _safeAreaRoot.anchorMax = new Vector2(area.xMax / resolution.x, area.yMax / resolution.y);
        _safeAreaRoot.offsetMin = _safeAreaRoot.offsetMax = Vector2.zero;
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
        if (arMascotRoot != null) arMascotRoot.SetActive(false);
        if (mascotSlotObject != null) mascotSlotObject.SetActive(false);
        if (mascotBubble != null) mascotBubble.Hide();
        RefreshSpawnLabel();
        _hud?.Refresh(false, _isArMascotSpawned, _needsKey);
    }

    public void OnContentPlaced(GameObject placedContent)
    {
        if (!CanPlaceOnGround) return;
        Transform stage = vuforiaGroundStage != null ? vuforiaGroundStage : placedContent?.transform;
        if (stage == null) return;
        Transform root = arMascotRoot.transform;
        root.SetParent(stage, false);
        root.localPosition = Vector3.zero;
        root.rotation = MascotModelAttacher.FaceCameraRotation(arCamera, stage.position);
        bool firstPlacement = !_isArMascotSpawned;
        _isArMascotSpawned = true;
        ApplyModeState(ScanModeState.ChatIdle, firstPlacement);
        if (!firstPlacement) _activeMascotAnim?.FollowCamera(arCamera);
    }

    public void OnSpawnToggleClicked()
    {
        if (!ChatEnabled || SettingsOpen) return;

        if (_isArMascotSpawned)
        {
            _hiding = true;
            if (mascotBubble != null) mascotBubble.Hide();
            SetControlsInteractable(false);
            if (chatController != null) chatController.SetInputEnabled(false);
            if (spawnToggleLabel != null) spawnToggleLabel.text = "Sampai nanti!";
            if (ActiveMascotAnim == null ||
                !ActiveMascotAnim.TryBurrow(_placeholder, Resources.Load<Texture2D>("Mascot/raku"), CompleteHide))
                CompleteHide();
        }
        else
        {
            SpawnInFrontOfCamera();
        }
    }

    private void CompleteHide()
    {
        _hiding = false;
        _playedEntry = false;
        _isArMascotSpawned = false;
        if (_activeMascotAnim != null) _activeMascotAnim.ResetPresentation();
        ApplyModeState(ScanModeState.ChatIdle, false);
        SetControlsInteractable(true);
    }

    public void EnsureSpawnedForChat()
    {
        if (!ChatEnabled || ChatMascotVisible) return;
        SpawnInFrontOfCamera();
    }

    public void SpawnInFrontOfCamera()
    {
        Camera cam = arCamera != null ? arCamera : FindVuforiaCamera();
        if (cam == null || arMascotRoot == null || !ChatEnabled) return;
        Transform root = arMascotRoot.transform;
        root.SetParent(null, true);
        // Hanya untuk tombol Panggil. Sisakan ruang untuk tunas saat Jump,
        // bubble, serta tombol bawah. Tap Ground Plane tetap memakai titik AR.
        float height = MascotModelAttacher.TargetHeightMeters * arRakuScaleMultiplier;
        float viewHeight = Mathf.Max(0.1f, Vector3.Distance(cam.ViewportToWorldPoint(new Vector3(.5f, 1f, 1f)),
            cam.ViewportToWorldPoint(new Vector3(.5f, 0f, 1f))));
        float distance = Mathf.Max(frontSpawnDistance, height / (0.4f * viewHeight));
        float feet = Mathf.Clamp(0.5f + frontSpawnVerticalOffset / (viewHeight * distance),
            0.20f, 0.62f - height / (viewHeight * distance));
        Vector3 position = cam.ViewportToWorldPoint(new Vector3(0.5f, feet, distance));
        root.SetPositionAndRotation(position, MascotModelAttacher.FaceCameraRotation(cam, position));
        arMascotRoot.SetActive(true);
        arMascotRoot.SendMessage("ResetTransform", SendMessageOptions.DontRequireReceiver);
        _isArMascotSpawned = true;
        ApplyModeState(ScanModeState.ChatIdle, true);
    }

    private void EnsureRakuAttached()
    {
        if (_activeMascotAnim != null || _placeholder == null) return;
        _activeMascotAnim = MascotModelAttacher.Attach(_placeholder.gameObject, useHud: true);
        if (_activeMascotAnim == null) return;

        _activeMascotAnim.Effects = _effects;
        // Kalibrasi skala sekali. Kamera potret memakai pengali yang sama.
        Transform model = _activeMascotAnim.transform;
        model.localScale *= arRakuScaleMultiplier;
        model.localPosition *= arRakuScaleMultiplier;
    }

    // ModeState
    public void ToggleMode()
    {
        if (_isScanning || _hiding || SettingsOpen) return;
        ScanModeState next = _currentState == ScanModeState.ChatIdle ? ScanModeState.ScanFraming : ScanModeState.ChatIdle;
        ApplyModeState(next, true);
    }

    public void ApplyModeState(ScanModeState state, bool showGreetingIfVisible)
    {
        if (_hiding) return;
        _idleSeconds = 0f;
        bool returningToChat = state != _currentState && state == ScanModeState.ChatIdle;
        if (state != _currentState) _activeMascotAnim?.ResetPresentation();
        _currentState = state;
        bool isScan = _currentState == ScanModeState.ScanFraming;

        if (bottomChatPanel != null) bottomChatPanel.SetActive(!isScan);
        if (spawnToggleButton != null) spawnToggleButton.gameObject.SetActive(!isScan);
        if (scanButton != null) scanButton.gameObject.SetActive(isScan);
        if (chatController != null) chatController.SetInputEnabled(!isScan && !_isScanning);

        if (isScan)
        {
            if (mascotSlotObject != null && mascotSlotRect != null && arCamera != null)
            {
                EnsureRakuAttached();
                mascotSlotObject.SetActive(true);
                mascotSlotRect.anchorMin = mascotSlotRect.anchorMax = new Vector2(0.5f, 0f);
                mascotSlotRect.anchoredPosition = new Vector2(scanMascotPos.x, 386f);
                mascotSlotRect.sizeDelta = new Vector2(260f, 312f);
                mascotSlotRect.localScale = new Vector3(scanMascotScale.x, scanMascotScale.y, 1f);
                if (_activeMascotAnim != null)
                {
                    if (_portrait == null)
                        _portrait = new RakuScanPortrait(arCamera, mascotSlotRect, _activeMascotAnim.transform, arRakuScaleMultiplier);
                    _portrait.Show();
                }
            }
            if (arMascotRoot != null) arMascotRoot.SetActive(false);
            if (bubblePanelRect != null)
            {
                bubblePanelRect.anchorMin = bubblePanelRect.anchorMax = new Vector2(0.5f, 0f);
                bubblePanelRect.anchoredPosition = new Vector2(scanBubblePos.x, 395f);
                bubblePanelRect.sizeDelta = scanBubbleSize;
            }
            string key = ResolveApiKey();
            _needsKey = string.IsNullOrWhiteSpace(key);
            RefreshScanLabel();
            if (mascotBubble != null && !_isScanning)
            {
                string problem = RakuGemini.CheckAccess(key);
                if (problem != null) mascotBubble.ShowMessage(problem);
                else if (showGreetingIfVisible) mascotBubble.ShowMessage("Arahkan kamera ke satu barang. Ketuk Pindai Sampah untuk mengirim fotonya.");
                else mascotBubble.SetVisible(true);
            }
        }
        else
        {
            if (bubblePanelRect != null)
                bubblePanelRect.anchorMin = bubblePanelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _portrait?.Hide();
            if (mascotSlotObject != null) mascotSlotObject.SetActive(false);
            if (arMascotRoot != null) arMascotRoot.SetActive(_isArMascotSpawned);
            if (!_isArMascotSpawned)
            {
                if (mascotBubble != null) mascotBubble.Hide();
            }
            else
            {
                EnsureRakuAttached();
                if (_activeMascotAnim != null && (!_playedEntry || returningToChat))
                    _activeMascotAnim.FollowCamera(arCamera);
                if (_activeMascotAnim != null && !_playedEntry)
                {
                    _playedEntry = true;
                    if (mascotBubble != null) mascotBubble.Hide();
                    _activeMascotAnim.PlayEntry(_placeholder, Resources.Load<Texture2D>("Mascot/raku"));
                }
                if (showGreetingIfVisible && _activeMascotAnim != null)
                    _activeMascotAnim.Greet(mascotBubble, "Halo! Aku Raku.", 1.8f);
            }
        }

        _hud?.Refresh(isScan, _isArMascotSpawned, _needsKey);
        RefreshSpawnLabel();
    }

    private void RefreshSpawnLabel()
    {
        if (spawnToggleLabel != null)
            spawnToggleLabel.text = _isArMascotSpawned ? "Sembunyikan" : "Panggil Raku";
    }

    private void RefreshAfterKeyChange()
    {
        if (!InChat) ApplyModeState(ScanModeState.ScanFraming, true);
    }

    private void RefreshScanLabel()
    {
        if (_scanLabel != null) _scanLabel.text = _needsKey ? "Pengaturan" : "Pindai Sampah";
    }

    // ScanAction
    public void OnScanButtonClicked()
    {
        if (_isScanning || _hiding || SettingsOpen) return;
        if (_currentState != ScanModeState.ScanFraming) ApplyModeState(ScanModeState.ScanFraming, false);

        string key = ResolveApiKey();
        string problem = RakuGemini.CheckAccess(key);
        if (problem != null)
        {
            ShowBubbleMessage(problem);
            if (string.IsNullOrWhiteSpace(key)) _hud?.OpenSettings();
            return;
        }

        _activeRequestId++;
        _activeScanCoroutine = StartCoroutine(CaptureAndScanRoutine(_activeRequestId, key));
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

    private IEnumerator CaptureAndScanRoutine(int requestId, string key)
    {
        _isScanning = true;
        _scanAwarded = false;
        SetControlsInteractable(false);
        if (chatController != null) chatController.SetInputEnabled(false);
        try
        {
            if (ActiveMascotAnim != null) ActiveMascotAnim.SetState(MascotAnimationController.State.Listen);
            ShowBubbleMessage("Memindai sampah...");
            if (hudController != null) hudController.SetStatus("Memproses...");
            yield return new WaitForEndOfFrame();
            if (requestId != _activeRequestId) yield break;

            var capture = RakuFrameCapture.Capture(arCamera != null ? arCamera : FindVuforiaCamera(),
                maxCaptureDimension, jpegQuality);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!capture.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (requestId != _activeRequestId) yield break;
            byte[] jpeg = capture.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? capture.Result : null;
            if (jpeg == null || jpeg.Length == 0)
            {
                ShowScanResult("Gagal mengambil foto kamera AR. Coba pindai lagi.", "Coba lagi");
                yield break;
            }

            string body = RakuGemini.BuildBody(RakuWasteGuide.ScanInstruction,
                "Apa benda utama pada foto ini dan bagaimana cara memilahnya?", jpeg, maxOutputTokens);
            RakuGemini.Result result = null;
            yield return RakuGemini.Generate(key, modelName, body, requestTimeoutSeconds, reply => result = reply);
            if (requestId != _activeRequestId) yield break;
            HandleScanReply(result);
        }
        finally
        {
            FinishScan(requestId);
        }
    }

    private void HandleScanReply(RakuGemini.Result result)
    {
        if (result == null || !result.Success)
        {
            ShowScanResult(result?.Error ?? RakuGemini.InvalidReply, "Scan gagal");
            return;
        }

        if (string.Equals(result.Text.Trim(' ', '.', '"'), "UNKNOWN", System.StringComparison.OrdinalIgnoreCase))
        {
            ShowScanResult("Gemini belum bisa mengenali benda di foto. Posisikan satu barang di tengah dan coba lagi.", "Coba lagi");
            return;
        }

        ShowScanResult(result.Text, "Mode Scan", true, TryAwardScanPointsOnce());
    }

    // PointsGuard
    private bool TryAwardScanPointsOnce()
    {
        if (_scanAwarded) return false;
        _scanAwarded = true;

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        int granted = pm != null && scanPointsReward > 0 ? pm.AwardScanPoints(scanPointsReward) : 0;
        if (hudController != null) hudController.RefreshPoints();
        return granted > 0;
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
        _hud?.SetInteractable(interactable);
        if (interactable) RefreshScanLabel();
        else if (_scanLabel != null) _scanLabel.text = "Memindai...";
        if (scanButton != null) scanButton.interactable = interactable;
        if (modeSwitchButton != null) modeSwitchButton.interactable = interactable;
        if (spawnToggleButton != null) spawnToggleButton.interactable = interactable;
    }

    private void ShowScanResult(string message, string hudStatus, bool success = false, bool earned = false)
    {
        ShowBubbleMessage(message);
        if (ActiveMascotAnim != null) ActiveMascotAnim.TalkFor(Mathf.Clamp(message.Length * 0.05f, 2.5f, 8f), success, earned);
        if (hudController != null) hudController.SetStatus(hudStatus);
    }

    private void ShowBubbleMessage(string message)
    {
        if (mascotBubble != null) mascotBubble.ShowMessage(MascotBubble.SanitizePlainText(message));
    }

    private string ResolveApiKey() =>
        string.IsNullOrWhiteSpace(apiKey) && chatController != null ? chatController.ApiKey : RakuGemini.ResolveKey(apiKey);
}
