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
    [SerializeField] private float chatPointCooldownSeconds = 3f;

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
    }

    private void OnEnable()
    {
        BindListeners();
    }

    private void OnDisable()
    {
        UnbindListeners();
    }

    private void OnDestroy()
    {
        UnbindListeners();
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
        _listenersBound = true;
    }

    private void UnbindListeners()
    {
        if (!_listenersBound) return;
        if (sendButton != null) sendButton.onClick.RemoveListener(OnSendClicked);
        _listenersBound = false;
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

        string resolvedKey = ResolveApiKey();
        if (string.IsNullOrEmpty(resolvedKey))
        {
            ShowReply("API Key belum diisi di Inspector atau GEMINI_API_KEY.");
            return;
        }

        inputField.text = string.Empty;
        StartCoroutine(SendGeminiRequestRoutine(prompt, resolvedKey));
    }

    private IEnumerator SendGeminiRequestRoutine(string userPrompt, string resolvedKey)
    {
        _isRequestInFlight = true;
        _pointsAwardedForCurrentRequest = false;
        SetInteractable(false);
        SetHudStatus("Memproses...");
        ShowReply("Raku sedang berpikir...");

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{modelName}:generateContent?key={resolvedKey}";
        string bodyJson = BuildRequestBodyJson(userPrompt);

        using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
        {
            byte[] rawBody = Encoding.UTF8.GetBytes(bodyJson);
            req.uploadHandler = new UploadHandlerRaw(rawBody);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 20;

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                string rawReply = ExtractReplyText(req.downloadHandler.text);
                string cleanReply = MascotBubble.SanitizePlainText(rawReply);
                ShowReply(string.IsNullOrWhiteSpace(cleanReply) ? "Maaf, coba tanyakan lagi." : cleanReply);
                TryAwardPointsOnce();
                SetHudStatus("RAG Siap");
            }
            else
            {
                ShowReply("Koneksi gagal. Coba lagi.");
                SetHudStatus("Offline");
                Debug.LogWarning($"[GeminiRagChatController] HTTP {req.responseCode}: {req.error}");
            }
        }

        _isRequestInFlight = false;
        SetInteractable(true);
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
        if (chatPointCooldownSeconds > 0f && now - _lastPointAwardTime < chatPointCooldownSeconds)
            return;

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

    private void ShowReply(string message)
    {
        string clean = MascotBubble.SanitizePlainText(message);
        if (mascotBubble != null) mascotBubble.ShowMessage(clean);
        if (bannerText != null) bannerText.text = _isRequestInFlight ? "Memproses..." : "RAG Siap";
    }

    private void SetHudStatus(string status)
    {
        if (hudController != null) hudController.SetStatus(status);
    }

    private static string EscapeJson(string s)
    {
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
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
        return sb.ToString().Trim();
    }
}