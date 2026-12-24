using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MascotIdleBubbleWaves : MonoBehaviour, IPointerClickHandler
{
    [Header("Bubble Targets")]
    [SerializeField] private GameObject bubbleRoot;
    [SerializeField] private TMP_Text bubbleText;
    [SerializeField] private Button clickTargetButton;

    [Header("Waves (RAKU)")]
    [SerializeField]
    private string[] waveMessages = new string[]
    {
        "Haloo, aku Raku! Cek poin harianmu lalu coba mode AR buat pilah sampah.",
        "Sisa makanan ke Organik, botol bersih ke Anorganik, baterai ke B3.",
        "Cup kopi berlapis plastik dan kardus berminyak rawan kontaminasi, cek dulu."
    };

    [SerializeField] private float waveIntervalSeconds = 60f;
    [SerializeField] private float charDelay = 0.02f;
    [SerializeField] private bool autoLoopWaves = true;

    private int _currentIndex;
    private Coroutine _cycleRoutine;
    private Coroutine _typeRoutine;
    private bool _bound;

    // Lifecycle
    private void OnEnable()
    {
        BindButton();
        if (bubbleRoot != null) bubbleRoot.SetActive(true);
        StartWaves();
    }

    private void OnDisable()
    {
        UnbindButton();
        StopAllRoutines();
    }

    private void OnDestroy()
    {
        UnbindButton();
        StopAllRoutines();
    }

    // ListenerBinding
    private void BindButton()
    {
        if (_bound || clickTargetButton == null) return;
        clickTargetButton.onClick.RemoveListener(AdvanceWaveNow);
        clickTargetButton.onClick.AddListener(AdvanceWaveNow);
        _bound = true;
    }

    private void UnbindButton()
    {
        if (!_bound || clickTargetButton == null) return;
        clickTargetButton.onClick.RemoveListener(AdvanceWaveNow);
        _bound = false;
    }

    // WaveControl
    public void StartWaves()
    {
        StopAllRoutines();
        if (waveMessages == null || waveMessages.Length == 0) return;

        _currentIndex = Mathf.Clamp(_currentIndex, 0, waveMessages.Length - 1);
        ShowWaveAt(_currentIndex);

        if (autoLoopWaves) _cycleRoutine = StartCoroutine(LoopWavesRoutine());
    }

    public void AdvanceWaveNow()
    {
        if (waveMessages == null || waveMessages.Length == 0) return;
        _currentIndex = (_currentIndex + 1) % waveMessages.Length;
        ShowWaveAt(_currentIndex);

        if (autoLoopWaves)
        {
            if (_cycleRoutine != null) StopCoroutine(_cycleRoutine);
            _cycleRoutine = StartCoroutine(LoopWavesRoutine());
        }
    }

    public void SetCustomMessage(string message)
    {
        StopAllRoutines();
        ShowRawText(SanitizePlainText(message));
    }

    private IEnumerator LoopWavesRoutine()
    {
        float wait = Mathf.Max(5f, waveIntervalSeconds);
        while (true)
        {
            yield return new WaitForSecondsRealtime(wait);
            _currentIndex = (_currentIndex + 1) % waveMessages.Length;
            ShowWaveAt(_currentIndex);
        }
    }

    private void ShowWaveAt(int index) => ShowRawText(SanitizePlainText(waveMessages[index]));

    private void ShowRawText(string text)
    {
        if (bubbleRoot != null) bubbleRoot.SetActive(true);
        if (bubbleText == null) return;
        if (_typeRoutine != null) StopCoroutine(_typeRoutine);
        _typeRoutine = StartCoroutine(TypeRoutine(text));
    }

    private IEnumerator TypeRoutine(string fullText)
    {
        StringBuilder sb = new StringBuilder(fullText.Length);
        bubbleText.text = string.Empty;
        for (int i = 0; i < fullText.Length; i++)
        {
            sb.Append(fullText[i]);
            bubbleText.text = sb.ToString();
            if (charDelay > 0f) yield return new WaitForSecondsRealtime(charDelay);
        }
        _typeRoutine = null;
    }

    private void StopAllRoutines()
    {
        if (_cycleRoutine != null) { StopCoroutine(_cycleRoutine); _cycleRoutine = null; }
        if (_typeRoutine != null) { StopCoroutine(_typeRoutine); _typeRoutine = null; }
    }

    // InputAndSanitizer
    public void OnPointerClick(PointerEventData eventData) => AdvanceWaveNow();

    private static string SanitizePlainText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        string s = raw.Replace("**", "").Replace("*", "").Replace("__", "").Replace("`", "").Replace("#", "");
        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsSurrogate(c)) continue;
            if (c > 0x2FFF && c < 0x10000) continue;
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }
}