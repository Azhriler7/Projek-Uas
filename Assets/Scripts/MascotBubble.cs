using System;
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
    [SerializeField] private int maxCharsPerWave = 110;
    [SerializeField] private float autoAdvanceSeconds = 4.2f;
    [SerializeField] private bool autoAdvanceWaves = true;

    private readonly List<string> _waves = new List<string>();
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

    public void Hide()
    {
        SetVisible(false);
    }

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
            if (multi)
                pageIndicatorText.text = $"{_currentWaveIndex + 1}/{_waves.Count}";
        }

        if (nextWaveButton != null)
            nextWaveButton.gameObject.SetActive(_waves.Count > 1);

        if (layoutRoot != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);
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

        string s = raw;
        s = Regex.Replace(s, @"[*_`~#]+", "");
        s = s.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");

        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsSurrogate(c)) continue;
            if (c >= 0x20 && c <= 0x7E)
                sb.Append(c);
            else if (c == '\u2013' || c == '\u2014')
                sb.Append('-');
            else if (c == '\u2018' || c == '\u2019')
                sb.Append('\'');
            else if (c == '\u201C' || c == '\u201D')
                sb.Append('"');
        }

        string normalized = Regex.Replace(sb.ToString(), @"\s{2,}", " ").Trim();
        return normalized;
    }
}