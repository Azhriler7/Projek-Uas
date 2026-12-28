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
            {"kardus bersih", "cardboard"}, {"kulit pisang", "peel"}, {"daun kering", "leaves"}, {"sisa nasi", "food"}
        };
        for (int i = 0; i < examples.GetLength(0); i++)
        {
            var rules = RakuWasteGuide.Retrieve(examples[i, 0]);
            var item = RakuWasteGuide.FromScan(examples[i, 1]);
            Check(item != null && rules.Count == 1 && rules[0] == item, examples[i, 0]);
            Check(RakuWasteGuide.LocalAnswer("", rules) == item.Answer, "scan/chat " + item.Id);
            Check(RakuWasteGuide.ScanInstruction.Contains(item.Id + " = "), "vision " + item.Id);
        }

        Check(RakuWasteGuide.Retrieve("kaki").Count == 0, "aki boundary");
        Check(RakuWasteGuide.Retrieve("non organik")[0].Category == "Anorganik", "non organik");
        Check(RakuWasteGuide.Retrieve("anorganik").Count == 1, "anorganik boundary");
        Check(RakuWasteGuide.Retrieve("daun, botol PET dan baterai").Count == 3, "multi");
        Check(RakuWasteGuide.Retrieve("daun dan daun").Count == 1, "duplicate");
        Check(RakuWasteGuide.Retrieve("Kenapa?", RakuWasteGuide.FromScan("food"))[0].Id == "food", "follow-up");
        Check(RakuWasteGuide.Retrieve("film?", RakuWasteGuide.FromScan("food")).Count == 0, "unrelated");
        Check(!RakuWasteGuide.CanParaphrase(RakuWasteGuide.Retrieve("aki")), "B3");
        Check(!RakuWasteGuide.CanParaphrase(RakuWasteGuide.Retrieve("kardus berminyak")), "contamination");
        Check(RakuWasteGuide.MatchesCategory("Daun masuk Organik.", RakuWasteGuide.FromScan("leaves")), "valid");
        Check(!RakuWasteGuide.MatchesCategory("Anorganik.", RakuWasteGuide.FromScan("leaves")), "wrong category");
        Check(!RakuWasteGuide.MatchesCategory("Organik dan B3.", RakuWasteGuide.FromScan("leaves")), "conflict");
        foreach (string id in new [] {null, "", "unknown", "battery can", "bottle.", "other"})
            Check(RakuWasteGuide.FromScan(id) == null, "invalid scan " + id);

        Check(RakuWasteGuide.Retrieve("kaleng bekas cat semprot")[0].Id == "aerosol", "aerosol priority");
        Check(RakuWasteGuide.Retrieve("Kalau berminyak?", RakuWasteGuide.FromScan("cardboard"))[0].Id == "oily_box", "dirty follow-up");
        Check(!RakuWasteGuide.MatchesCategory("Bukan organik.", RakuWasteGuide.FromScan("food")), "negation");
        Check(!RakuWasteGuide.MatchesCategory("Non organik.", RakuWasteGuide.FromScan("food")), "separate prefix");
        string mixed = RakuWasteGuide.LocalAnswer("", RakuWasteGuide.Retrieve("kardus berminyak dan baterai"));
        Check(mixed.Contains("drop box B3") && mixed.Contains("bagian bersih"), "mixed instructions");
        Check(RakuWasteGuide.LocalAnswer("Halo Raku!", RakuWasteGuide.Retrieve("Halo Raku!")).Contains("Halo"), "greeting");
        Check(RakuWasteGuide.LocalAnswer("xyz", RakuWasteGuide.Retrieve("xyz")) == RakuWasteGuide.Unknown, "offline clarification");
        Check(RakuWasteGuide.LocalAnswer("botol kaca", RakuWasteGuide.Retrieve("botol kaca")).Contains("pengumpulan kaca"), "glass");
        Check(RakuWasteGuide.LocalAnswer("", RakuWasteGuide.Retrieve("B3")).Contains("drop box"), "B3 topic");
        const string prompt = "Botol \"plastik\"\n\\ \t?";
        string context = RakuWasteGuide.LocalAnswer(prompt, RakuWasteGuide.Retrieve(prompt));
        var body = JObject.Parse(RakuGemini.BuildBody(RakuGemini.ChatInstruction(context), prompt, null, 160));
        Check((string)body["contents"][0]["parts"][0]["text"] == prompt, "prompt serialization");
        Check(body["systemInstruction"].ToString().Contains("PET") && !body["systemInstruction"].ToString().Contains("baterai"), "retrieval");
        var image = JObject.Parse(RakuGemini.BuildBody("scan", "id", new byte[]{1,2,3}, 140));
        Check((string)image["contents"][0]["parts"][1]["inlineData"]["data"] == "AQID", "image serialization");
        Check(!RakuGemini.Available(""), "no key");
        const string response = "{\"candidates\":[{\"finishReason\":\"STOP\",\"content\":{\"parts\":[{\"thought\":true,\"text\":\"ignore\"},{\"text\":\"battery\"}]}}]}";
        Check(RakuGemini.ReadReply(200, response) == "battery", "success");
        foreach (var code in new [] {0, 400, 401, 403, 404, 429, 500, 503})
            Check(RakuGemini.ReadReply(code, response) == null, "HTTP " + code);
        foreach (string bad in new [] {null, "", "broken", "{}", "{\"candidates\":[]}", "{\"error\":{\"code\":403}}",
                                      response.Replace("battery", "  "), response.Replace("STOP","SAFETY"), response.Replace("STOP","MAX_TOKENS")})
            Check(RakuGemini.ReadReply(200, bad) == null, "bad response");
        Debug.Log($"[Raku] {_checks} checks passed.");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
