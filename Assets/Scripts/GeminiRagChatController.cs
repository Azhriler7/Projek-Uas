using System;
using System.Collections;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

public class GeminiRagChatController : MonoBehaviour
{
    [SerializeField] private VuforiaMascotAnchor mascotAnchor;
    [SerializeField] private CameraFallbackSpawner fallbackSpawner;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private TMP_Text bannerText;

    [Header("Gemini Config")]
    [SerializeField] private string apiKey = "";
    [SerializeField] private string model = "gemini-2.0-flash";

    private readonly string[] _campusDocs =
    {
        "Sampah organik (sisa makanan, daun, kulit buah) masuk ke tong hijau untuk kompos.",
        "Sampah anorganik (botol plastik, kaleng, kertas bersih) masuk ke tong kuning untuk daur ulang.",
        "Sampah B3 (baterai bekas, lampu, obat kadaluarsa) bawa ke drop point B3 kampus.",
        "Wadah minuman plastik dikosongkan dan dibilas singkat sebelum dibuang."
    };

    private MascotBubble GetActiveBubble()
    {
        if (fallbackSpawner != null && fallbackSpawner.CurrentBubble != null)
            return fallbackSpawner.CurrentBubble;
        if (mascotAnchor != null && mascotAnchor.ActiveMascot != null)
            return mascotAnchor.ActiveMascot;
        return null;
    }

    public void OnSendClicked()
    {
        string query = inputField != null ? inputField.text.Trim() : "";
        if (string.IsNullOrEmpty(query)) return;

        inputField.text = "";

        MascotBubble bubble = GetActiveBubble();
        if (bubble == null)
        {
            SetBanner("Klik tombol Spawn dulu agar maskot muncul.");
            return;
        }

        bubble.ShowMessage("...");
        SetBanner("Memproses...");
        StartCoroutine(RequestGemini(query, bubble));
    }

    private string RetrieveContext(string query)
    {
        string[] tokens = query.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join("\n", _campusDocs
            .Select(doc => new { Doc = doc, Score = tokens.Count(t => doc.ToLower().Contains(t)) })
            .OrderByDescending(x => x.Score)
            .Take(2)
            .Select(x => "- " + x.Doc));
    }

    private IEnumerator RequestGemini(string query, MascotBubble bubble)
    {
        string ctx = RetrieveContext(query);
        string prompt =
            "Kamu maskot kampus bergaya komik. Jawab maksimal 2 kalimat singkat sesuai konteks:\n" +
            ctx + "\nPertanyaan: " + query;

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";
        string body = JsonUtility.ToJson(new GeminiRequest
        {
            contents = new[] { new Content { parts = new[] { new Part { text = prompt } } } }
        });

        using UnityWebRequest req = new UnityWebRequest(url, "POST");
        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            SetBanner($"Error {req.responseCode}: pakai jawaban lokal.");
            if (bubble != null) bubble.ShowMessage(ctx.Replace("- ", ""));
            yield break;
        }

        GeminiResponse res = JsonUtility.FromJson<GeminiResponse>(req.downloadHandler.text);
        string reply = res?.candidates?.FirstOrDefault()?.content?.parts?.FirstOrDefault()?.text?.Trim();

        bool pointsAwarded = false;
        SetBanner("");
        if (bubble != null)
            bubble.ShowMessage(string.IsNullOrEmpty(reply) ? "Coba tanya lagi ya!" : reply);

        // Award RAG chat points once per successful reply (avoid double-award)
        if (!pointsAwarded && !string.IsNullOrEmpty(reply))
        {
            pointsAwarded = true;
            AwardRagPoints(5);
        }
    }

    // Points integration helpers (call NotifyScanSuccess once per verified scan)
    private void AwardRagPoints(int amount)
    {
        LocalPointsManager.Instance?.AwardRagChatPoints(amount);
    }

    public void NotifyScanSuccess(int amount = 10)
    {
        LocalPointsManager.Instance?.AwardScanPoints(amount);
    }

    private void SetBanner(string text)
    {
        if (bannerText != null) bannerText.text = text;
    }

    [Serializable] private class GeminiRequest { public Content[] contents; }
    [Serializable] private class Content { public Part[] parts; }
    [Serializable] private class Part { public string text; }
    [Serializable] private class GeminiResponse { public Candidate[] candidates; }
    [Serializable] private class Candidate { public Content content; }
}