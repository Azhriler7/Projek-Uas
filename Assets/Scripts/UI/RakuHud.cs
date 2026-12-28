using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Symbol = RakuHudIcon.Symbol;

// Menggunakan kontrol dan referensi scene yang sudah ada, hanya selama runtime.
internal sealed partial class RakuHud
{
    private static readonly Color Forest = new Color32(30, 83, 59, 255);
    private static readonly Color Ink = new Color32(28, 64, 47, 255);
    private static readonly Color Cream = new Color32(255, 248, 229, 255);
    private static readonly Color Mint = new Color32(213, 241, 181, 255);
    private readonly Button _chat, _scan;
    private readonly GameObject _hint;
    private readonly RakuHudIcon _frame, _action;
    private readonly Sprite _pill;
    private readonly TMP_FontAsset _font;

    public RakuHud(RectTransform safe, Button track, Button spawn, Button capture, Action<bool> select, RakuFeedback effects, Action keyChanged)
    {
        _pill = track.image.sprite;
        _font = track.GetComponentInChildren<TMP_Text>(true).font;
        Transform top = safe.Find("TopBar");
        StyleHeader(top);
        StyleComposer(safe.Find("BottomChatPanel"));
        if (effects != null)
        {
            Image face = Panel("Suara", safe.Find("TopBar"), Cream, 104);
            face.raycastTarget = true;
            face.gameObject.AddComponent<LayoutElement>().preferredWidth = 104;
            var sound = face.gameObject.AddComponent<Button>();
            sound.targetGraphic = face;
            var glyph = Icon(face.transform, effects.Muted ? Symbol.Muted : Symbol.Sound, 48, 0, Ink);
            sound.onClick.AddListener(() =>
            {
                effects.ToggleMute();
                glyph.symbol = effects.Muted ? Symbol.Muted : Symbol.Sound;
                glyph.SetVerticesDirty();
            });
        }

        track.enabled = false;
        foreach (Transform child in track.transform) child.gameObject.SetActive(false);
        // Pakai ruang status di baris yang sama dengan poin dan suara.
        Transform status = top.Find("StatusPill");
        status.gameObject.SetActive(false);
        track.transform.SetParent(top, false);
        track.transform.SetSiblingIndex(status.GetSiblingIndex());
        var layout = track.GetComponent<LayoutElement>() ?? track.gameObject.AddComponent<LayoutElement>();
        layout.flexibleWidth = 1;
        layout.preferredWidth = 456;
        layout.preferredHeight = 104;
        Paint(track.image, Cream, 104);
        _chat = Tab(track.transform, "Chat", false, select);
        _scan = Tab(track.transform, "Scan", true, select);

        Position((RectTransform)spawn.transform, 1, 0, -28, 196, 314, 110);
        StyleButton(spawn, Forest, 110, 34);
        var hint = Panel("Petunjuk", safe, Cream, 110);
        _hint = hint.gameObject;
        Position(hint.rectTransform, 0, 0, 28, 196, 0, 110);
        hint.rectTransform.anchorMax = Vector2.right;
        hint.rectTransform.sizeDelta = new Vector2(-392, 110);
        Label(hint.transform, "Arahkan kamera ke lantai, lalu ketuk untuk memanggil Raku.", 30, Ink, 26, 26);

        Position((RectTransform)capture.transform, 0.5f, 0, 0, 50, 524, 132);
        StyleButton(capture, Forest, 132, 38);
        Stretch(capture.GetComponentInChildren<TMP_Text>(true).rectTransform, 75, 12);
        _action = Icon(capture.transform, Symbol.Camera, 53, -172, Color.white);
        _frame = Icon(safe, Symbol.Frame, 1, 0, Color.white);
        RectTransform frame = _frame.rectTransform;
        frame.SetAsFirstSibling();
        frame.anchorMin = new Vector2(0.12f, 0);
        frame.anchorMax = new Vector2(0.88f, 1);
        frame.offsetMin = new Vector2(0, 610);
        frame.offsetMax = new Vector2(0, -176);
        CreateSettings(safe, top, keyChanged);
    }

    private void StyleHeader(Transform top)
    {
        if (top == null) return;
        ((RectTransform)top).sizeDelta = new Vector2(0, 140);
        top.GetComponent<Image>().color = Color.clear;
        var group = top.GetComponent<HorizontalLayoutGroup>();
        group.padding = new RectOffset(28, 28, 24, 12);
        group.spacing = 16;
        var back = top.Find("BackButton").GetComponent<Button>();
        back.GetComponent<LayoutElement>().preferredWidth = 104;
        StyleButton(back, Cream, 104, 30);
        back.GetComponentInChildren<TMP_Text>(true).gameObject.SetActive(false);
        Icon(back.transform, Symbol.Back, 46, 0, Ink);

        Transform points = top.Find("PointsPill");
        points.GetComponent<LayoutElement>().preferredWidth = 184;
        Paint(points.GetComponent<Image>(), Mint, 104);
        Icon(points, Symbol.Leaf, 48, -48, Forest);
        var tally = points.GetComponentInChildren<TMP_Text>();
        TextStyle(tally, 38, Ink);
        Stretch(tally.rectTransform, 66, 10);
    }

    private static void StyleComposer(Transform composer)
    {
        if (composer == null) return;
        ((RectTransform)composer).sizeDelta = new Vector2(-56, 150);
        composer.GetComponent<Image>().color = Cream;
        HideBorder(composer);
        var input = composer.GetComponentInChildren<TMP_InputField>(true);
        var placeholder = input.placeholder as TMP_Text;
        if (placeholder != null)
        {
            placeholder.text = "Tanya Raku tentang sampah...";
            placeholder.fontSize = 34;
            placeholder.fontStyle = FontStyles.Normal;
            placeholder.color = new Color32(79, 103, 87, 255);
        }
        input.textComponent.fontSize = 34;
        input.textComponent.color = Ink;
        input.textComponent.richText = false;
        input.GetComponent<Image>().color = Color.white;
        var send = composer.Find("SendButton").GetComponent<Button>();
        send.GetComponent<LayoutElement>().preferredWidth = 188;
        StyleButton(send, Forest, 114, 36);
    }

    private Button Tab(Transform parent, string name, bool scan, Action<bool> select)
    {
        Image face = Panel(name, parent, Forest, 88);
        RectTransform rect = face.rectTransform;
        rect.anchorMin = new Vector2(scan ? 0.5f : 0f, 0f);
        rect.anchorMax = new Vector2(scan ? 1f : 0.5f, 1f);
        rect.offsetMin = new Vector2(scan ? 3f : 8f, 8f);
        rect.offsetMax = new Vector2(scan ? -8f : -3f, -8f);
        face.raycastTarget = true;
        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        Label(face.transform, name, 35, Ink, 48, 0);
        Icon(face.transform, scan ? Symbol.Camera : Symbol.Chat, 40, -61, Ink);
        button.onClick.AddListener(() => select(scan));
        return button;
    }

    public void Refresh(bool scanning, bool spawned, bool needsKey)
    {
        Select(_chat, !scanning);
        Select(_scan, scanning);
        _hint.SetActive(!scanning && !spawned);
        _frame.gameObject.SetActive(scanning && !needsKey);
        _action.symbol = needsKey ? Symbol.Settings : Symbol.Camera;
        _action.SetVerticesDirty();
    }

    public void SetInteractable(bool enabled)
    {
        _chat.interactable = enabled;
        _scan.interactable = enabled;
        _settingsButton.interactable = enabled;
    }

    private static void Select(Button tab, bool active)
    {
        tab.image.color = active ? Forest : Color.clear;
        tab.GetComponentInChildren<TMP_Text>(true).color = active ? Color.white : Ink;
        tab.GetComponentInChildren<RakuHudIcon>(true).color = active ? Color.white : Ink;
    }

    private static void HideBorder(Transform parent)
    {
        Transform border = parent.Find("Border");
        if (border != null) border.gameObject.SetActive(false);
    }

    private static void StyleButton(Button button, Color color, float height, int size)
    {
        Paint(button.image, color, height);
        HideBorder(button.transform);
        TextStyle(button.GetComponentInChildren<TMP_Text>(true), size, Color.white);
    }

    private static void TextStyle(TMP_Text label, int size, Color color)
    {
        label.fontStyle = FontStyles.Bold;
        label.color = color;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size - 6;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
    }

    private Image Panel(string name, Transform parent, Color color, float height)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        image.sprite = _pill;
        Paint(image, color, height);
        return image;
    }

    private static void Paint(Image image, Color color, float height)
    {
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 64f / height;
        image.color = color;
    }

    private void Label(Transform parent, string message, int size, Color tint, int left, int right)
    {
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.font = _font;
        label.text = message;
        TextStyle(label, size, tint);
        Stretch(label.rectTransform, left, right);
    }

    private static RakuHudIcon Icon(Transform parent, Symbol symbol, float side, float x, Color tint)
    {
        var icon = new GameObject(symbol.ToString(), typeof(RectTransform), typeof(RakuHudIcon)).GetComponent<RakuHudIcon>();
        icon.transform.SetParent(parent, false);
        Position(icon.rectTransform, 0.5f, 0.5f, x, 0, side, side);
        icon.symbol = symbol;
        icon.color = tint;
        icon.raycastTarget = false;
        return icon;
    }

    private static void Position(RectTransform rect, float ax, float ay, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(ax, ay);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private static void Stretch(RectTransform rect, float left, float right)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, 0);
        rect.offsetMax = new Vector2(-right, 0);
    }
}
