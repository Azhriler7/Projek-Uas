using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class GeminiRagChatController : MonoBehaviour
{
    [Header("Gemini Config")]
    [SerializeField] private string modelName = "gemini-3.5-flash-lite";
    [SerializeField] private string apiKey = "";
    [SerializeField] private int pointsPerValidReply = 5;

    [Header("AR & UI References")]
    [SerializeField] private VuforiaMascotAnchor mascotAnchor;
    [SerializeField] private CameraFallbackSpawner fallbackSpawner;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private Button sendButton;
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private ArHudController hudController;

    private bool _isRequestInFlight;
    private bool _pointsAwardedForCurrentRequest;

    // Lifecycle
    private void Awake()
    {
        if (hudController == null) hudController = FindObjectOfType<ArHudController>();
        if (sendButton != null) sendButton.onClick.AddListener(OnSendClicked);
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
            SetBanner("API Key belum diisi di Inspector atau Environment.");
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
        SetBanner("Maskot sedang berpikir...");

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{modelName}:generateContent?key={resolvedKey}";
        string escapedPrompt = EscapeJson(userPrompt);
        string bodyJson = $"{{\"contents\":[{{\"parts\":[{{\"text\":\"Jawab singkat dalam Bahasa Indonesia sebagai asisten pilah sampah kampus: {escapedPrompt}\"}}]}}]}}";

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
                string reply = ExtractReplyText(req.downloadHandler.text);
                SetBanner(string.IsNullOrEmpty(reply) ? "Maaf, coba tanyakan lagi." : reply);
                TryAwardPointsOnce();
                SetHudStatus("RAG Siap");
            }
            else
            {
                SetBanner("Koneksi gagal. Coba lagi.");
                SetHudStatus("Offline");
                Debug.LogWarning($"[GeminiRagChatController] Request error: {req.error}");
            }
        }

        _isRequestInFlight = false;
        SetInteractable(true);
    }

    // PointsGuard
    private void TryAwardPointsOnce()
    {
        if (_pointsAwardedForCurrentRequest) return;
        _pointsAwardedForCurrentRequest = true;

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        if (pm != null && pointsPerValidReply > 0)
        {
            pm.AwardRagChatPoints(pointsPerValidReply);
        }

        if (hudController != null)
        {
            hudController.RefreshPoints();
        }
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

    private void SetBanner(string message)
    {
        if (bannerText != null) bannerText.text = message;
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
        const string marker = "\"text\": \"";
        int idx = json.IndexOf(marker, StringComparison.Ordinal);
        if (idx < 0) return string.Empty;

        int start = idx + marker.Length;
        StringBuilder sb = new StringBuilder();
        for (int i = start; i < json.Length; i++)
        {
            char c = json[i];
            if (c == '\\' && i + 1 < json.Length)
            {
                char next = json[++i];
                if (next == 'n') sb.Append('\n');
                else if (next == '"' || next == '\\') sb.Append(next);
                continue;
            }
            if (c == '"') break;
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }
}