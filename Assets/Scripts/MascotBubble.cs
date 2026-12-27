using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MascotBubble : MonoBehaviour
{
    [Header("Bubble References")]
    [SerializeField] private GameObject bubbleRoot;
    [SerializeField] private TMP_Text bubbleText;
    [SerializeField] private RectTransform layoutRoot;
    [SerializeField] private RectTransform tailRect;
    [SerializeField] private Button nextWaveButton;
    [SerializeField] private TMP_Text pageIndicatorText;

    [Header("Paging Settings")]
    [SerializeField] private int maxCharsPerWave = 115;
    [SerializeField] private float autoAdvanceSeconds = 4.2f;
    [SerializeField] private bool autoAdvanceWaves = true;

    private readonly List<string> _waves = new List<string>();
    private const float TailHeight = RakuBubbleShape.TailHeight;
    private int _currentWaveIndex;
    private Coroutine _waveRoutine;
    private bool _listenersBound;

    // Lifecycle
    private void Awake()
    {
        if (bubbleRoot == null) bubbleRoot = gameObject;
        if (layoutRoot == null && bubbleRoot != null)
            layoutRoot = bubbleRoot.GetComponent<RectTransform>();
    }

    private void OnEnable()
    {
        if (!_listenersBound && nextWaveButton != null)
        {
            nextWaveButton.onClick.RemoveListener(AdvanceWave);
            nextWaveButton.onClick.AddListener(AdvanceWave);
            _listenersBound = true;
        }
    }

    private void OnDisable()
    {
        if (_listenersBound && nextWaveButton != null)
            nextWaveButton.onClick.RemoveListener(AdvanceWave);
        _listenersBound = false;
        StopWaveRoutine();
    }

    private void OnDestroy()
    {
        if (_listenersBound && nextWaveButton != null)
            nextWaveButton.onClick.RemoveListener(AdvanceWave);
        _listenersBound = false;
        StopWaveRoutine();
    }

    // Dipakai MascotModelAttacher saat bubble dibuat runtime.
    public void BindRuntime(GameObject root, TMP_Text text)
    {
        bubbleRoot = root;
        bubbleText = text;
        layoutRoot = root != null ? root.GetComponent<RectTransform>() : null;
    }

    // PublicAPI
    public void ShowMessage(string message)
    {
        string clean = SanitizePlainText(message);
        if (string.IsNullOrWhiteSpace(clean))
        {
            Hide();
            return;
        }

        StopWaveRoutine();
        _waves.Clear();
        BuildWaves(clean, _waves, Mathf.Max(40, maxCharsPerWave));
        _currentWaveIndex = 0;

        SetVisible(true);
        RenderCurrentWave();

        if (_waves.Count > 1 && autoAdvanceWaves)
            _waveRoutine = StartCoroutine(AutoAdvanceRoutine());
    }

    public void SetText(string message)
    {
        string clean = SanitizePlainText(message);
        StopWaveRoutine();
        _waves.Clear();
        _waves.Add(clean);
        _currentWaveIndex = 0;
        RenderCurrentWave();
    }

    public void AdvanceWave()
    {
        if (_waves.Count <= 1) return;
        StopWaveRoutine();
        _currentWaveIndex = (_currentWaveIndex + 1) % _waves.Count;
        RenderCurrentWave();
        if (autoAdvanceWaves)
            _waveRoutine = StartCoroutine(AutoAdvanceRoutine());
    }

    public void SetVisible(bool visible)
    {
        if (bubbleRoot != null) bubbleRoot.SetActive(visible);
        if (!visible) StopWaveRoutine();
    }

    public void Hide() => SetVisible(false);

    // WavePaging
    private void RenderCurrentWave()
    {
        if (bubbleText != null)
        {
            bubbleText.text = (_waves.Count > 0 && _currentWaveIndex < _waves.Count)
                ? _waves[_currentWaveIndex]
                : string.Empty;
        }

        if (pageIndicatorText != null)
        {
            bool multi = _waves.Count > 1;
            pageIndicatorText.gameObject.SetActive(multi);
            if (multi) pageIndicatorText.text = $"{_currentWaveIndex + 1}/{_waves.Count}";
        }

        if (nextWaveButton != null)
            nextWaveButton.gameObject.SetActive(_waves.Count > 1);

        ResizeBubbleForText(bubbleText != null ? bubbleText.text : string.Empty);


    }

    private IEnumerator AutoAdvanceRoutine()
    {
        float delay = Mathf.Max(1.8f, autoAdvanceSeconds);
        while (_currentWaveIndex < _waves.Count - 1)
        {
            yield return new WaitForSecondsRealtime(delay);
            _currentWaveIndex++;
            RenderCurrentWave();
        }
        _waveRoutine = null;
    }

    private void StopWaveRoutine()
    {
        if (_waveRoutine != null)
        {
            StopCoroutine(_waveRoutine);
            _waveRoutine = null;
        }
    }

    private static void BuildWaves(string text, List<string> output, int limit)
    {
        string remaining = text.Trim();
        while (remaining.Length > limit)
        {
            int cut = FindSafeBreakIndex(remaining, limit);
            string chunk = remaining.Substring(0, cut).Trim();
            if (!string.IsNullOrEmpty(chunk)) output.Add(chunk);
            remaining = remaining.Substring(cut).Trim();
        }
        if (!string.IsNullOrEmpty(remaining)) output.Add(remaining);
    }

    private static int FindSafeBreakIndex(string text, int maxLen)
    {
        int len = Mathf.Min(maxLen, text.Length - 1);
        for (int i = len; i >= maxLen / 2; i--)
        {
            char c = text[i];
            if (c == '.' || c == '!' || c == '?') return i + 1;
        }
        for (int i = len; i >= maxLen / 2; i--)
        {
            char c = text[i];
            if (c == ',' || c == ';' || c == ':') return i + 1;
        }
        for (int i = len; i >= 1; i--)
        {
            if (char.IsWhiteSpace(text[i])) return i;
        }
        return len;
    }

    // TextSanitizer
    public static string SanitizePlainText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;

        string s = Regex.Replace(raw, @"[*_`~#]+", "");
        s = s.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");

        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsSurrogate(c)) continue;
            if (c >= 0x20 && c <= 0x7E) sb.Append(c);
            else if (c == '\u2013' || c == '\u2014') sb.Append('-');
            else if (c == '\u2018' || c == '\u2019') sb.Append('\'');
            else if (c == '\u201C' || c == '\u201D') sb.Append('"');
        }

        return Regex.Replace(sb.ToString(), @"\s{2,}", " ").Trim();
    }

    // SproutBubble (HUD-Safe: hanya ubah RectTransform milik bubbleRoot sendiri)
    private void ResizeBubbleForText(string message)
    {
        if (bubbleRoot == null || bubbleText == null) return;

        RectTransform selfRect = layoutRoot != null ? layoutRoot : bubbleRoot.GetComponent<RectTransform>();
        if (selfRect == null) return;

        // Sembunyikan border putih lama dari MascotRagSceneBuilder agar tidak bertabrakan
        Transform oldBorder = bubbleRoot.transform.Find("Border");
        if (oldBorder != null) oldBorder.gameObject.SetActive(false);

        Transform oldTail = bubbleRoot.transform.Find("BubbleTail");
        if (oldTail != null) oldTail.gameObject.SetActive(false);

        bubbleText.raycastTarget = false;
        bubbleText.enableAutoSizing = true;
        bubbleText.fontSizeMin = 22f;
        bubbleText.fontSizeMax = 33f;

        const float maxTextWidth = 560f;
        Vector2 preferred = bubbleText.GetPreferredValues(message, maxTextWidth, 0f);

        float bodyWidth = Mathf.Clamp(preferred.x + 84f, 340f, 680f);
        float bodyHeight = Mathf.Clamp(preferred.y + 64f, 128f, 260f);
        float totalHeight = bodyHeight + TailHeight;

        selfRect.sizeDelta = new Vector2(bodyWidth, totalHeight);

        RakuBubbleShape.Attach(bubbleRoot);
        EnsureSproutDecoration(bubbleRoot.transform);

        RectTransform textRect = bubbleText.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(36f, TailHeight + 14f);
        textRect.offsetMax = new Vector2(-36f, -18f);
        textRect.SetAsLastSibling();
    }

    private static void EnsureSproutDecoration(Transform parent)
    {
        Transform existing = parent.Find("BubbleSprout");
        Image img = existing != null ? existing.GetComponent<Image>() : null;
        if (img == null)
        {
            GameObject obj = new GameObject("BubbleSprout", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            img = obj.GetComponent<Image>();
        }

        if (img.sprite == null)
        {
            Sprite sp = Resources.Load<Sprite>("Mascot/bubble-sprout");
            if (sp == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Mascot/bubble-sprout");
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp != null) img.sprite = sp;
        }

        img.color = Color.white;
        img.preserveAspect = true;
        img.raycastTarget = false;

        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(88f, 48f);
        rt.anchoredPosition = new Vector2(56f, 14f);
    }

    public static void ApplySproutStyle(GameObject targetRoot, TMP_Text targetText, float bodyWidth, float bodyHeight)
    {
        if (targetRoot == null) return;

        Transform oldBorder = targetRoot.transform.Find("Border");
        if (oldBorder != null) oldBorder.gameObject.SetActive(false);

        RectTransform rt = targetRoot.GetComponent<RectTransform>();
        if (rt != null) rt.sizeDelta = new Vector2(bodyWidth, bodyHeight + TailHeight);

        RakuBubbleShape.Attach(targetRoot);
        EnsureSproutDecoration(targetRoot.transform);

        if (targetText != null)
        {
            RectTransform tr = targetText.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(40f, TailHeight + 14f);
            tr.offsetMax = new Vector2(-40f, -18f);
            tr.SetAsLastSibling();
        }
    }
}