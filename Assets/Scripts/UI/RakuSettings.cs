using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Symbol = RakuHudIcon.Symbol;

internal sealed partial class RakuHud
{
    private Button _settingsButton, _remove, _save;
    private GameObject _overlay;
    private TMP_InputField _keyField;
    private TMP_Text _notice;
    private bool _confirmRemove;
    private Action _keyChanged;

    public bool SettingsOpen => _overlay != null && _overlay.activeSelf;

    private void CreateSettings(RectTransform safe, Transform top, Action keyChanged)
    {
        _keyChanged = keyChanged;
        _settingsButton = ActionButton("Pengaturan", top, Cream);
        _settingsButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 104;
        Icon(_settingsButton.transform, Symbol.Settings, 49, 0, Ink);
        _settingsButton.onClick.AddListener(OpenSettings);

        var backdrop = new GameObject("PengaturanGemini", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        _overlay = backdrop.gameObject;
        _overlay.SetActive(false);
        backdrop.transform.SetParent(safe, false);
        Stretch(backdrop.rectTransform, 0, 0);
        backdrop.color = new Color32(9, 32, 25, 158);
        backdrop.gameObject.AddComponent<Button>().onClick.AddListener(CloseSettings);

        var card = Panel("Panel", backdrop.transform, Cream, 112);
        var composer = safe.Find("BottomChatPanel").GetComponent<Image>();
        card.sprite = composer.sprite;
        card.type = composer.type;
        card.pixelsPerUnitMultiplier = composer.pixelsPerUnitMultiplier;
        card.raycastTarget = true;
        var rect = card.rectTransform;
        Position(rect, 0.5f, 1, 0, -174, 0, 628);
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = new Vector2(-96, 628);
        // Intersep sentuhan di area kosong kartu agar tidak menutup dialog.
        card.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();

        var close = ActionButton("Tutup", rect, Color.clear);
        Position((RectTransform)close.transform, 1, 1, -24, -22, 94, 94);
        Icon(close.transform, Symbol.Close, 38, 0, Ink);
        close.onClick.AddListener(CloseSettings);
        Caption(rect, "Pengaturan", 48, 38, 65, Ink);
        Caption(rect, "API key Gemini", 35, 143, 50, Forest);
        Caption(rect, "Satu kunci untuk Chat dan Scan.", 32, 193, 46, Ink).fontStyle = FontStyles.Normal;

        var source = safe.Find("BottomChatPanel").GetComponentInChildren<TMP_InputField>(true);
        _keyField = UnityEngine.Object.Instantiate(source, rect, false);
        _keyField.name = "GeminiKey";
        _keyField.interactable = true;
        _keyField.SetTextWithoutNotify("");
        _keyField.contentType = TMP_InputField.ContentType.Password;
        _keyField.lineType = TMP_InputField.LineType.SingleLine;
        _keyField.characterLimit = 256;
        _keyField.asteriskChar = '*';
        _keyField.richText = false;
        _keyField.textComponent.richText = false;
        SetRow((RectTransform)_keyField.transform, 256, 112, 50, 258);
        var paste = ActionButton("Tempel", rect, Mint);
        Position((RectTransform)paste.transform, 1, 1, -50, -256, 190, 112);
        Label(paste.transform, "Tempel", 33, Ink, 10, 10);
        paste.onClick.AddListener(() =>
        {
            string key = GUIUtility.systemCopyBuffer?.Trim();
            if (string.IsNullOrEmpty(key) || key.Length > _keyField.characterLimit)
            {
                Notice("Salin API key terlebih dahulu.", true);
                return;
            }
            _keyField.text = key;
        });

        _notice = Caption(rect, "", 30, 378, 80, Ink);
        _notice.fontStyle = FontStyles.Normal;
        _keyField.onValueChanged.AddListener(_ => ResetNotice());
        _remove = ActionButton("Hapus", rect, Color.clear);
        Position((RectTransform)_remove.transform, 0, 1, 50, -480, 342, 104);
        Label(_remove.transform, "Hapus kunci", 32, Forest, 0, 0);
        _remove.onClick.AddListener(RemoveKey);
        _save = ActionButton("Simpan", rect, Forest);
        Label(_save.transform, "Simpan", 36, Color.white, 12, 12);
        _save.onClick.AddListener(SaveKey);
    }

    private Button ActionButton(string name, Transform parent, Color color)
    {
        var image = Panel(name, parent, color, 104);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        return button;
    }

    private TMP_Text Caption(Transform parent, string message, int size, float y, float height, Color tint)
    {
        var label = new GameObject("Teks", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.font = _font;
        TextStyle(label, size, tint);
        label.text = message;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        SetRow(label.rectTransform, y, height, 54, 64);
        return label;
    }

    private static void SetRow(RectTransform rect, float y, float height, float left, float right)
    {
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 1);
        rect.offsetMin = new Vector2(left, -y - height);
        rect.offsetMax = new Vector2(-right, -y);
    }

    public void OpenSettings()
    {
        _overlay.transform.SetAsLastSibling();
        _overlay.SetActive(true);
        ResetNotice();
    }

    public void CloseSettings()
    {
        if (!SettingsOpen) return;
        _keyField.DeactivateInputField();
        _keyField.SetTextWithoutNotify("");
        _overlay.SetActive(false);
    }

    private void Notice(string text, bool error = false)
    {
        _notice.text = text;
        _notice.color = error ? new Color32(151, 54, 39, 255) : Forest;
    }

    private void ResetNotice()
    {
        _confirmRemove = false;
        bool hasKey = RakuKeyStore.Current.Length > 0;
        _remove.gameObject.SetActive(hasKey);
        SetRow((RectTransform)_save.transform, 480, 104, hasKey ? 418 : 50, 50);
        ((TMP_Text)_keyField.placeholder).text = hasKey ? "Masukkan kunci baru" : "Masukkan API key";
        Notice(!hasKey ? "Chat dan Scan memerlukan API key dan internet." :
            RakuKeyStore.Temporary ? "Kunci hanya aktif sampai aplikasi ditutup." :
            "Kunci tersimpan di perangkat ini.");
    }

    private void SaveKey()
    {
        string key = _keyField.text.Trim();
        if (key.Length == 0)
        {
            Notice("Masukkan API key Gemini dulu.", true);
            return;
        }
        foreach (char c in key)
        {
            if (c > 32 && c < 127) continue;
            Notice("Periksa kunci dan hapus spasi di dalamnya.", true);
            return;
        }
        RakuGemini.SetUserKey(key);
        _keyChanged();
        if (RakuKeyStore.Temporary)
        {
            _keyField.SetTextWithoutNotify("");
            ResetNotice();
            return;
        }
        CloseSettings();
    }

    private void RemoveKey()
    {
        if (!_confirmRemove)
        {
            _confirmRemove = true;
            Notice("Ketuk Hapus kunci sekali lagi untuk menghapusnya.", true);
            return;
        }
        RakuGemini.SetUserKey("");
        _keyChanged();
        CloseSettings();
    }
}
