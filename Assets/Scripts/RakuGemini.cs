using System;
using System.Collections;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

public static class RakuGemini
{
    public const string DefaultModel = "gemini-3.5-flash-lite";
    public const string MissingKey = "API key belum dipasang. Buka Pengaturan untuk memasukkan API key Gemini.";
    public const string Offline = "Tidak ada koneksi internet. Periksa jaringan lalu coba lagi.";
    public const string InvalidReply = "Jawaban Gemini tidak terbaca. Coba lagi.";
    private static int _keyVersion;

    public sealed class Result
    {
        public readonly string Text;
        public readonly string Error;
        public bool Success => Error == null;

        private Result(string text, string error) { Text = text; Error = error; }
        public static Result Fail(string error) => new Result(null, error);
        public static Result Reply(string text) => new Result(text, null);
    }

    internal static void SetUserKey(string key)
    {
        RakuKeyStore.Set(key);
        _keyVersion++;
    }

    public static string ResolveKey(string configured)
    {
        if (RakuKeyStore.Current.Length > 0) return RakuKeyStore.Current;
        string key = string.IsNullOrWhiteSpace(configured)
            ? Environment.GetEnvironmentVariable("GEMINI_API_KEY") : configured;
        return (key ?? "").Trim();
    }

    public static string CheckAccess(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return MissingKey;
        return Application.internetReachability == NetworkReachability.NotReachable ? Offline : null;
    }

    public static string ChatInstruction(string context) =>
        "Kamu Raku, rakun ramah yang membantu memilah sampah di kampus. " +
        "Jawab pesan pengguna secara langsung dalam bahasa Indonesia, maksimal dua kalimat singkat tanpa markup. " +
        "Tanggapi sapaan, tes dan obrolan ringan secara wajar. Jangan mengarang identitas pengguna. " +
        "Untuk pertanyaan sampah, gunakan referensi kampus jika relevan, pertahankan aturan B3 dan pemisahan bahan. " +
        "Untuk benda lain, bantu berdasarkan bahan atau tanyakan detail yang diperlukan. " +
        "Jangan mengarang fasilitas kampus." +
        (string.IsNullOrWhiteSpace(context) ? "" : "\nReferensi kampus:\n" + context);

    public static string BuildBody(string instruction, string prompt, byte[] jpeg, int maxTokens)
    {
        var parts = new JArray(new JObject { ["text"] = prompt });
        if (jpeg != null)
            parts.Add(new JObject { ["inlineData"] = new JObject {
                ["mimeType"] = "image/jpeg", ["data"] = Convert.ToBase64String(jpeg)
            } });

        return new JObject
        {
            ["systemInstruction"] = new JObject { ["parts"] = new JArray(new JObject { ["text"] = instruction }) },
            ["contents"] = new JArray(new JObject { ["role"] = "user", ["parts"] = parts }),
            ["generationConfig"] = new JObject { ["maxOutputTokens"] = Mathf.Clamp(maxTokens, 512, 1024) }
        }.ToString(Formatting.None);
    }

    public static IEnumerator Generate(string key, string model, string body, float timeout, Action<Result> onReply)
    {
        string problem = CheckAccess(key);
        if (problem != null)
        {
            onReply(Result.Fail(problem));
            yield break;
        }
        int version = _keyVersion;
        string name = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
        string url = "https://generativelanguage.googleapis.com/v1beta/models/" +
                     UnityWebRequest.EscapeURL(name) + ":generateContent";
        using (var request = new UnityWebRequest(url, "POST"))
        {
            UnityWebRequestAsyncOperation operation;
            try
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("x-goog-api-key", key);
                request.redirectLimit = 0;
                request.timeout = Mathf.Clamp(Mathf.RoundToInt(timeout), 5, 60);
                operation = request.SendWebRequest();
            }
            catch (Exception)
            {
                onReply(Result.Fail("Permintaan Gemini gagal dimulai. Periksa koneksi dan API key."));
                yield break;
            }

            yield return operation;
            Result result;
            if (version != _keyVersion)
                result = Result.Fail("API key berubah. Coba kirim lagi.");
            else if (request.result == UnityWebRequest.Result.ConnectionError)
                result = Result.Fail((request.error ?? "").IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "Gemini terlalu lama merespons. Coba lagi."
                    : "Tidak bisa terhubung ke Gemini. Periksa koneksi internet.");
            else
                result = ReadReply(request.responseCode, request.downloadHandler?.text);

            if (!result.Success)
                Debug.LogWarning($"[Raku] Gemini gagal (HTTP {request.responseCode}, {request.result}).");
            onReply(result);
        }
    }

    // Jangan teruskan pesan mentah dari server ke UI atau log. Pesan itu
    // dapat memuat data permintaan atau identitas proyek.
    private static string ApiError(long code, JObject error)
    {
        string status = error?["status"]?.ToString() ?? "";
        string message = error?["message"]?.ToString() ?? "";
        bool perDay = false, perMinute = false;
        bool invalid = message.IndexOf("API key not valid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       message.IndexOf("API key expired", StringComparison.OrdinalIgnoreCase) >= 0;
        if (error?["details"] is JArray details)
        {
            foreach (JToken detail in details)
            {
                if (!(detail is JObject info)) continue;
                string reason = info["reason"]?.ToString();
                if (reason == "API_KEY_INVALID" || reason == "API_KEY_EXPIRED") invalid = true;
                if (!(info["violations"] is JArray violations)) continue;
                foreach (JToken violation in violations)
                {
                    string quota = (violation as JObject)?["quotaId"]?.ToString() ?? "";
                    perDay |= quota.IndexOf("PerDay", StringComparison.OrdinalIgnoreCase) >= 0;
                    perMinute |= quota.IndexOf("PerMinute", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
        }
        if (message.IndexOf("reported as leaked", StringComparison.OrdinalIgnoreCase) >= 0)
            return "API key diblokir karena terindikasi bocor. Buat kunci baru lalu ganti di Pengaturan.";
        if (invalid || code == 401 || status == "UNAUTHENTICATED")
            return "API key tidak valid atau kedaluwarsa. Ganti di Pengaturan.";
        if (code == 429 || status == "RESOURCE_EXHAUSTED")
        {
            if (perDay) return "Kuota harian Gemini habis (429). Cek kuota proyek di Google AI Studio.";
            if (perMinute) return "Batas per menit Gemini tercapai (429). Tunggu sebentar lalu coba lagi.";
            return "Kuota atau batas permintaan Gemini tercapai (429). Cek kuota di Google AI Studio.";
        }
        if (code == 403 || status == "PERMISSION_DENIED")
            return "Akses Gemini ditolak (403). Periksa izin dan pembatasan API key di Google AI Studio.";
        if (code == 404) return "Model Gemini tidak tersedia (404). Periksa konfigurasi model.";
        if (code == 408 || code == 504) return "Gemini terlalu lama merespons. Coba lagi.";
        if (code >= 500) return "Layanan Gemini sedang bermasalah (" + code + "). Coba lagi nanti.";
        if (code == 400) return "Gemini menolak permintaan (400). Periksa konfigurasi permintaan dan model.";
        if (code <= 0) return "Gagal terhubung ke Gemini. Periksa koneksi internet.";
        return "Permintaan Gemini gagal (HTTP " + code + "). Coba lagi.";
    }

    public static Result ReadReply(long code, string json)
    {
        JObject root = null;
        if (!string.IsNullOrWhiteSpace(json))
        {
            try { root = JObject.Parse(json); }
            catch (JsonException) { /* Gunakan status HTTP meski respons bukan JSON. */ }
        }
        var error = root?["error"] as JObject;
        if (code != 200 || error != null)
        {
            if (code == 200 && long.TryParse(error?["code"]?.ToString(), out long embedded))
                code = embedded;
            return Result.Fail(ApiError(code, error));
        }

        const string blocked = "Gemini memblokir respons ini. Coba pertanyaan atau foto lain.";
        if ((root?["promptFeedback"] as JObject)?["blockReason"] != null) return Result.Fail(blocked);
        if (!(root?["candidates"] is JArray candidates) || candidates.Count == 0 ||
            !(candidates[0] is JObject candidate)) return Result.Fail(InvalidReply);
        string finish = candidate["finishReason"]?.ToString();
        if (finish == "MAX_TOKENS") return Result.Fail("Jawaban Gemini terpotong. Coba minta jawaban lebih singkat.");
        if (finish == "SAFETY" || finish == "BLOCKLIST" || finish == "PROHIBITED_CONTENT" || finish == "RECITATION")
            return Result.Fail(blocked);
        if (finish != "STOP" || !((candidate["content"] as JObject)?["parts"] is JArray parts))
            return Result.Fail(InvalidReply);

        var output = new StringBuilder();
        foreach (JToken part in parts)
        {
            if (!(part is JObject obj) || obj["text"]?.Type != JTokenType.String) continue;
            if (obj["thought"] != null && (obj["thought"].Type != JTokenType.Boolean || (bool)obj["thought"])) continue;
            output.Append((string)obj["text"]);
        }
        string reply = MascotBubble.SanitizePlainText(output.ToString());
        return string.IsNullOrWhiteSpace(reply) ? Result.Fail(InvalidReply) : Result.Reply(reply);
    }
}
