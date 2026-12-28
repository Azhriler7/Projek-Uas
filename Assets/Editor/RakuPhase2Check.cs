using System;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public static class RakuPhase2Check
{
    private static int _checks;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Raku check failed: " + name);
        _checks++;
    }

    [MenuItem("Tools/Raku/Check waste guide")]
    public static void Run()
    {
        _checks = 0;
        string[,] examples = {
            {"baterai bekas", "battery"}, {"Lampu NEON?", "neon"}, {"Kaleng aerosol!", "aerosol"},
            {"power bank", "electronics"}, {"cup kopi", "coffee_cup"}, {"Kardus-berminyak", "oily_box"},
            {"botol plastik PET", "bottle"}, {"kaleng soda", "can"}, {"kertas HVS", "paper"},
            {"kardus bersih", "cardboard"}, {"kulit pisang", "peel"}, {"daun kering", "leaves"}, {"sisa nasi", "food"},{"bungkus paket plastik","mailer"}
        };
        for (int i = 0; i < examples.GetLength(0); i++)
        {
            var rules = RakuWasteGuide.Retrieve(examples[i, 0]);
            Check(rules.Count==1 && rules[0].Id==examples[i,1],"retrieve "+examples[i,0]);
            Check(RakuWasteGuide.Context(rules).Contains(rules[0].Advice),"reference "+examples[i,0]);
            Check(RakuWasteGuide.ScanInstruction.Contains(rules[0].Name),"scan reference "+examples[i,0]);
        }
        Check(RakuWasteGuide.Retrieve("kaki").Count == 0, "aki boundary");
        Check(RakuWasteGuide.Retrieve("non organik")[0].Category == "Anorganik", "non organik");
        Check(RakuWasteGuide.Retrieve("anorganik").Count == 1, "anorganik boundary");
        Check(RakuWasteGuide.Retrieve("daun, botol PET dan baterai").Count == 3, "multi");
        Check(RakuWasteGuide.Retrieve("daun dan daun").Count == 1, "duplicate");
        Check(RakuWasteGuide.Retrieve("Kenapa?", RakuWasteGuide.Retrieve("sisa nasi")[0])[0].Id == "food", "follow-up");
        Check(RakuWasteGuide.Retrieve("film?", RakuWasteGuide.Retrieve("sisa nasi")[0]).Count == 0, "unrelated");
        Check(RakuWasteGuide.Retrieve("kaleng bekas cat semprot")[0].Id == "aerosol", "aerosol priority");
        Check(RakuWasteGuide.Retrieve("Kalau berminyak?", RakuWasteGuide.Retrieve("kardus")[0])[0].Id == "oily_box", "dirty follow-up");
        const string prompt = "Botol \"plastik\"\n\\ \t?";
        string context = RakuWasteGuide.Context(RakuWasteGuide.Retrieve(prompt));
        var body = JObject.Parse(RakuGemini.BuildBody(RakuGemini.ChatInstruction(context), prompt, null, 160));
        Check((string)body["contents"][0]["parts"][0]["text"] == prompt, "prompt serialization");
        Check(body["systemInstruction"].ToString().Contains("PET") && !body["systemInstruction"].ToString().Contains("baterai"), "retrieval");
        var image = JObject.Parse(RakuGemini.BuildBody("scan", "id", new byte[]{1,2,3}, 140));
        Check((string)image["contents"][0]["parts"][1]["inlineData"]["data"] == "AQID", "image serialization");
        Check(RakuGemini.CheckAccess("")==RakuGemini.MissingKey, "no key");
        const string response = "{\"candidates\":[{\"finishReason\":\"STOP\",\"content\":{\"parts\":[{\"thought\":true,\"text\":\"ignore\"},{\"text\":\"battery\"}]}}]}";
        Check(RakuGemini.ReadReply(200, response).Text == "battery", "success");
        foreach (var code in new [] {0, 400, 401, 403, 404, 429, 500, 503})
            Check(!RakuGemini.ReadReply(code, response).Success, "HTTP " + code);
        foreach (string bad in new [] {null, "", "broken", "{}", "{\"candidates\":[]}", "{\"error\":{\"code\":403}}",
                                      response.Replace("battery", "  "), response.Replace("STOP","SAFETY"), response.Replace("STOP","MAX_TOKENS")})
            Check(!RakuGemini.ReadReply(200, bad).Success, "bad response");
        void Error(int code,string json,string expected) {
            var r=RakuGemini.ReadReply(code,json);
            Check(r.Text==null && r.Error.Contains(expected) && !r.Error.Contains("do-not-show"),"error "+code+" "+expected);
        }
        Error(400,@"{""error"":{""message"":""do-not-show"",""details"":[{""reason"":""API_KEY_INVALID""}]}}","tidak valid");
        Error(403,"bad gateway","ditolak");
        Error(429,"{}","Kuota");
        const string daily = @"{""error"":{""details"":[{""violations"":[{""quotaId"":""RequestsPerDayPerProject""}]}]}}";
        Error(429,daily,"harian");
        Error(429,daily.Replace("PerDay","PerMinute"),"per menit");
        Error(403,@"{""error"":{""message"":""Your API key was reported as leaked""}}","bocor");
        Error(400,@"{""error"":{""message"":""API key not valid. do-not-show""}}","tidak valid");
        Error(200,@"{""error"":{""code"":429,""message"":""do-not-show""}}","Kuota");
        Error(400,"{}","400");
        Error(401,"{}","tidak valid");
        Error(404,"{}","Model");
        Error(503,"{}","503");
        Error(0,null,"koneksi");
        Error(200,response.Replace("STOP","MAX_TOKENS"),"terpotong");
        Error(200,response.Replace("STOP","SAFETY"),"memblokir");
        Error(200,@"{""promptFeedback"":{""blockReason"":""SAFETY""}}","memblokir");
        Error(200,@"{""candidates"":[{}]}","terbaca");
        Error(200,@"{""error"":{""message"":{}}}","gagal");
        Debug.Log($"[Raku] {_checks} checks passed.");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
