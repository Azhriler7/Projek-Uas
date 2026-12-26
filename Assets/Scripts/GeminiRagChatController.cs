using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class GeminiRagChatController : MonoBehaviour
{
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

    [Header("Gemini Config")]
    [SerializeField] private string modelName = "gemini-3.5-flash-lite";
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

    public string ApiKey => apiKey;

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
        _isRequestInFlight = false;
    }

    private void OnDestroy()
    {
        UnbindListeners();
        _isRequestInFlight = false;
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
        }
        _listenersBound = true;
    }

    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        if (sendButton != null) sendButton.onClick.RemoveListener(OnSendClicked);
        if (inputField != null) inputField.onSubmit.RemoveListener(OnInputSubmitted);
        _listenersBound = false;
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

        string prompt = inputField.text != null ? inputField.text.Trim() : string.Empty;
        if (string.IsNullOrEmpty(prompt)) return;

        EnsureMascotSpawnedForChat();
        MascotAnimationController animator = GetActiveAnimator();
        if (animator != null) animator.SetState(MascotAnimationController.State.Listen);

        string resolvedKey = ResolveApiKey();
        if (string.IsNullOrEmpty(resolvedKey))
        {
            ShowReply("API Key belum diisi di Inspector atau GEMINI_API_KEY.", "Cek Key");
            return;
        }

        string resolvedModel = string.IsNullOrWhiteSpace(modelName) ? "gemini-3.5-flash-lite" : modelName.Trim();
        inputField.text = string.Empty;
        StartCoroutine(SendGeminiRequestRoutine(prompt, resolvedModel, resolvedKey));
    }

    private void EnsureMascotSpawnedForChat()
    {
        if (!autoSpawnMascotOnSend) return;
        if (wasteScanController == null) wasteScanController = FindObjectOfType<WasteScanController>();
        if (wasteScanController != null) wasteScanController.EnsureSpawnedForChat();
    }

    private IEnumerator SendGeminiRequestRoutine(string userPrompt, string resolvedModel, string resolvedKey)
    {
        _isRequestInFlight = true;
        _pointsAwardedForCurrentRequest = false;
        SetInteractable(false);
        ShowReply("Raku sedang berpikir...", "Memproses...");

        if (wasteScanController != null && wasteScanController.ActiveMascotAnim != null)
            wasteScanController.ActiveMascotAnim.SetState(MascotAnimationController.State.Listen);

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{resolvedModel}:generateContent?key={UnityWebRequest.EscapeURL(resolvedKey)}";
        string bodyJson = BuildRequestBodyJson(userPrompt);

        string finalMessage = "Maaf, coba tanyakan lagi.";
        string finalStatus = "RAG Siap";
        bool shouldAwardPoints = false;

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(bodyJson));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = Mathf.Clamp(Mathf.RoundToInt(requestTimeoutSeconds), 5, 60);

            yield return req.SendWebRequest();
            string rawBodyText = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;

            if (req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300)
            {
                string cleaned = MascotBubble.SanitizePlainText(ExtractReplyText(rawBodyText, out string apiError));
                if (!string.IsNullOrWhiteSpace(cleaned))
                {
                    finalMessage = cleaned;
                    shouldAwardPoints = true;
                    finalStatus = "RAG Siap";
                }
                else if (!string.IsNullOrWhiteSpace(apiError))
                {
                    finalMessage = "Respons model bermasalah. Cek nama model di Inspector.";
                    finalStatus = "Error API";
                    Debug.LogWarning($"[GeminiRagChatController] API error: {apiError}");
                }
            }
            else
            {
                long code = req.responseCode;
                finalMessage = BuildHttpErrorMessage(code, req.result);
                finalStatus = code == 0 ? "Timeout" : $"Error {code}";
                Debug.LogWarning($"[GeminiRagChatController] HTTP {code} ({req.result}): {req.error} | {Truncate(rawBodyText, 240)}");
            }
        }

        try
        {
            ShowReply(finalMessage, finalStatus);
            if (wasteScanController != null && wasteScanController.ActiveMascotAnim != null)
            {
                float talkSec = Mathf.Clamp(finalMessage.Length * 0.06f, 2.5f, 8f);
                wasteScanController.ActiveMascotAnim.TalkFor(talkSec);
            }
            if (shouldAwardPoints) TryAwardPointsOnce();
        }
        finally
        {
            _isRequestInFlight = false;
            SetInteractable(true);
        }
    }

    // PromptBody
    private string BuildRequestBodyJson(string userPrompt)
    {
        string sys =
            "Kamu adalah Raku, maskot edukasi pilah sampah kampus. " +
            "Jawab sangat singkat (1 sampai 2 kalimat) dalam Bahasa Indonesia polos tanpa markdown, tanpa tanda bintang, tanpa pagar, dan tanpa emoji atau emotikon. " +
            "Gunakan aturan pilah kampus: Organik, Anorganik, dan B3, termasuk kontaminasi cup kopi dan kardus berminyak.";

        return "{" +
               $"\"systemInstruction\":{{\"parts\":[{{\"text\":\"{EscapeJson(sys)}\"}}]}}," +
               "\"contents\":[{\"parts\":[{\"text\":\"" + EscapeJson(userPrompt) + "\"}]}]," +
               $"\"generationConfig\":{{\"maxOutputTokens\":{Mathf.Max(32, maxOutputTokens)},\"temperature\":0.25}}" +
               "}";
    }

    // PointsGuard
    private void TryAwardPointsOnce()
    {
        if (_pointsAwardedForCurrentRequest) return;
        _pointsAwardedForCurrentRequest = true;

        float now = Time.unscaledTime;
        if (chatPointCooldownSeconds > 0f && now - _lastPointAwardTime < chatPointCooldownSeconds) return;

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        if (pm != null && pointsPerValidReply > 0)
        {
            int granted = pm.AwardRagChatPoints(pointsPerValidReply);
            if (granted > 0) _lastPointAwardTime = now;
        }
        if (hudController != null) hudController.RefreshPoints();
    }

    // Helpers
    private string ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(apiKey)) return apiKey.Trim();
        string envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        return string.IsNullOrWhiteSpace(envKey) ? string.Empty : envKey.Trim();
    }

    private void SetInteractable(bool state)
    {
        if (sendButton != null) sendButton.interactable = state;
        if (inputField != null) inputField.interactable = state;
    }

    private MascotAnimationController GetActiveAnimator()
    {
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

    private void ShowReply(string message, string status)
    {
        string clean = MascotBubble.SanitizePlainText(message);
        if (mascotBubble != null) mascotBubble.ShowMessage(clean);
        if (status != "Memproses...")
        {
            MascotAnimationController animator = GetActiveAnimator();
            if (animator != null) animator.TalkFor(TalkDuration(clean));
        }
        if (bannerText != null) bannerText.text = status;
        if (hudController != null) hudController.SetStatus(status);
    }

    private static string BuildHttpErrorMessage(long code, UnityWebRequest.Result result)
    {
        if (code == 0 || result == UnityWebRequest.Result.ConnectionError) return "Koneksi gagal atau timeout. Coba lagi.";
        if (code == 400) return "Permintaan chat tidak valid.";
        if (code == 401 || code == 403) return "API Key ditolak. Periksa key di Inspector.";
        if (code == 404) return "Model chat tidak ditemukan. Cek nama model.";
        if (code == 429) return "Batas kuota chat tercapai. Tunggu sebentar.";
        if (code >= 500) return "Server Gemini sedang sibuk. Coba lagi.";
        return "Chat gagal diproses. Coba lagi.";
    }

    private static string EscapeJson(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");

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

    private static string Truncate(string s, int maxLen) =>
        string.IsNullOrEmpty(s) || s.Length <= maxLen ? s : s.Substring(0, maxLen) + "...";
}