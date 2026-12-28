using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GeminiRagChatController : MonoBehaviour
{
    [Header("Gemini Config")]
    [SerializeField] private string modelName = RakuGemini.DefaultModel;
    [SerializeField] private string apiKey = "";
    [SerializeField] private int pointsPerValidReply = 5;
    [SerializeField] private int maxOutputTokens = 160;
    [SerializeField] private float requestTimeoutSeconds = 15f;
    [SerializeField] private float chatPointCooldownSeconds = 3f;

    [Header("Auto Spawn On Chat")]
    [SerializeField] private bool autoSpawnMascotOnSend = true;
    [SerializeField] private WasteScanController wasteScanController;

    [Header("AR & UI References")]
    [SerializeField] private VuforiaMascotAnchor mascotAnchor;
    [SerializeField] private CameraFallbackSpawner fallbackSpawner;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private Button sendButton;
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private MascotBubble mascotBubble;
    [SerializeField] private ArHudController hudController;

    internal string ApiKey => RakuGemini.ResolveKey(apiKey);
    private RakuWasteGuide.Rule _previousItem;

    public bool IsEngaged => _isRequestInFlight || (inputField != null &&
        (inputField.isFocused || !string.IsNullOrWhiteSpace(inputField.text)));
    private bool _isRequestInFlight;
    private bool _pointsAwardedForCurrentRequest;
    private bool _listenersBound;
    private float _lastPointAwardTime = -999f;

    // Lifecycle
    private void Awake()
    {
        if (hudController == null) hudController = FindObjectOfType<ArHudController>();
        if (mascotBubble == null) mascotBubble = FindObjectOfType<MascotBubble>();
        if (wasteScanController == null) wasteScanController = FindObjectOfType<WasteScanController>();
    }

    private void OnEnable() => BindListeners();

    private void OnDisable()
    {
        UnbindListeners();
        StopAllCoroutines();
        _isRequestInFlight = false;
        _previousItem = null;
        SetInputEnabled(wasteScanController == null || wasteScanController.ChatEnabled);
    }

    // ListenerBinding
    private void BindListeners()
    {
        if (_listenersBound) return;
        if (sendButton != null)
        {
            sendButton.onClick.RemoveListener(OnSendClicked);
            sendButton.onClick.AddListener(OnSendClicked);
        }
        if (inputField != null)
        {
            inputField.onSubmit.RemoveListener(OnInputSubmitted);
            inputField.onSubmit.AddListener(OnInputSubmitted);
            inputField.onSelect.AddListener(StartTyping);
            inputField.onDeselect.AddListener(StopTyping);
        }
        _listenersBound = true;
    }

    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        if (sendButton != null) sendButton.onClick.RemoveListener(OnSendClicked);
        if (inputField != null)
        {
            inputField.onSubmit.RemoveListener(OnInputSubmitted);
            inputField.onSelect.RemoveListener(StartTyping);
            inputField.onDeselect.RemoveListener(StopTyping);
        }
        _listenersBound = false;
    }

    private void StartTyping(string _)
    {
        if (wasteScanController != null) wasteScanController.FocusInput(true);
    }

    private void StopTyping(string _)
    {
        if (wasteScanController != null) wasteScanController.FocusInput(false);
    }

    private void OnInputSubmitted(string _)
    {
        OnSendClicked();
    }

    // PublicState
    public void SetInputEnabled(bool enabled)
    {
        bool allow = enabled && !_isRequestInFlight;
        if (inputField != null) inputField.interactable = allow;
        if (sendButton != null) sendButton.interactable = allow;
    }

    // SendRequest
    public void OnSendClicked()
    {
        if (_isRequestInFlight || inputField == null) return;
        if (wasteScanController != null && (!wasteScanController.ChatEnabled || wasteScanController.SettingsOpen)) return;

        string prompt = inputField.text != null ? inputField.text.Trim() : string.Empty;
        if (string.IsNullOrEmpty(prompt)) return;

        EnsureMascotSpawnedForChat();
        MascotAnimationController animator = GetActiveAnimator();
        if (animator != null) animator.SetState(MascotAnimationController.State.Listen);

        inputField.text = string.Empty;
        StartCoroutine(SendGeminiRequestRoutine(prompt));
    }

    private void EnsureMascotSpawnedForChat()
    {
        if (!autoSpawnMascotOnSend) return;
        if (wasteScanController == null) wasteScanController = FindObjectOfType<WasteScanController>();
        if (wasteScanController != null) wasteScanController.EnsureSpawnedForChat();
    }

    private IEnumerator SendGeminiRequestRoutine(string prompt)
    {
        _isRequestInFlight = true;
        _pointsAwardedForCurrentRequest = false;
        SetInputEnabled(false);
        try
        {
            var rules = RakuWasteGuide.Retrieve(prompt, _previousItem);
            string answer = RakuWasteGuide.LocalAnswer(prompt, rules);
            string status = RakuGemini.LocalStatus;
            _previousItem = rules.Count == 1 && rules[0].Id != null ? rules[0] : null;

            // Pertahankan petunjuk khusus dan B3 secara utuh, termasuk saat ada koneksi.
            string key = ApiKey;
            if (RakuGemini.Available(key) && RakuWasteGuide.CanParaphrase(rules))
            {
                ShowReply("Raku sedang berpikir...", "Memproses...");
                string body = RakuGemini.BuildBody(RakuGemini.ChatInstruction(rules[0].Answer), prompt, null, maxOutputTokens);
                string reply = null;
                yield return RakuGemini.Generate(key, modelName, body, requestTimeoutSeconds, text => reply = text);
                string clean = MascotBubble.SanitizePlainText(reply);
                if (RakuWasteGuide.MatchesCategory(clean, rules[0]))
                {
                    answer = clean;
                    status = "Chat Raku";
                }
            }

            if (wasteScanController != null && !wasteScanController.ChatMascotVisible) yield break;
            bool earned = rules.Count > 0 && TryAwardPointsOnce();
            ShowReply(answer, status, earned);
        }
        finally
        {
            _isRequestInFlight = false;
            SetInputEnabled(wasteScanController == null || wasteScanController.ChatEnabled);
        }
    }

    // PointsGuard
    private bool TryAwardPointsOnce()
    {
        if (_pointsAwardedForCurrentRequest || pointsPerValidReply <= 0) return false;
        _pointsAwardedForCurrentRequest = true;

        float now = Time.unscaledTime;
        if (chatPointCooldownSeconds > 0f && now - _lastPointAwardTime < chatPointCooldownSeconds) return false;

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        int granted = pm != null ? pm.AwardRagChatPoints(pointsPerValidReply) : 0;
        if (granted > 0) _lastPointAwardTime = now;
        if (hudController != null) hudController.RefreshPoints();
        return granted > 0;
    }

    // Helpers
    private MascotAnimationController GetActiveAnimator()
    {
        if (wasteScanController != null) return wasteScanController.ActiveMascotAnim;
        if (fallbackSpawner != null && fallbackSpawner.CurrentAnimator != null)
            return fallbackSpawner.CurrentAnimator;
        if (mascotAnchor != null && mascotAnchor.ActiveAnimator != null)
            return mascotAnchor.ActiveAnimator;
        return null;
    }

    private static float TalkDuration(string text)
    {
        int length = string.IsNullOrEmpty(text) ? 0 : text.Length;
        return Mathf.Clamp(0.6f + length * 0.025f, 1.5f, 6f);
    }

    private void ShowReply(string message, string status, bool earned = false)
    {
        string clean = MascotBubble.SanitizePlainText(message);
        // Jangan timpa petunjuk Scan dengan balasan chat yang terlambat.
        if (wasteScanController != null && !wasteScanController.ChatMascotVisible) return;
        MascotBubble activeBubble = mascotBubble;
        if (wasteScanController == null)
        {
            if (fallbackSpawner != null && fallbackSpawner.CurrentBubble != null)
                activeBubble = fallbackSpawner.CurrentBubble;
            else if (mascotAnchor != null && mascotAnchor.ActiveMascot != null)
                activeBubble = mascotAnchor.ActiveMascot;
        }
        if (activeBubble != null) activeBubble.ShowMessage(clean);
        if (status != "Memproses...")
        {
            MascotAnimationController animator = GetActiveAnimator();
            if (animator != null) animator.TalkFor(TalkDuration(clean), earned, earned);
        }
        if (bannerText != null) bannerText.text = status;
        if (hudController != null) hudController.SetStatus(status);
    }
}
