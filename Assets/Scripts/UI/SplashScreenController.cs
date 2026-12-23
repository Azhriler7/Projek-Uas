using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SplashScreenController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup contentCanvasGroup;
    [SerializeField] private Slider loadingBar;
    [SerializeField] private TMP_Text statusText;

    [Header("Transition Settings")]
    [SerializeField] private string nextSceneName = "02_MainMenu";
    [SerializeField] private float fadeInDuration = 0.55f;
    [SerializeField] private float loadingDuration = 1.8f;

    [Header("Status Messages")]
    [SerializeField] private string[] statusMessages =
    {
        "Menyiapkan ruang pilah...",
        "Memuat panduan sampah...",
        "Siap digunakan"
    };

    private Slider _cachedSlider;
    private Image _fillImage;

    private void Awake()
    {
        if (contentCanvasGroup != null)
        {
            contentCanvasGroup.alpha = 0f;
            contentCanvasGroup.interactable = false;
            contentCanvasGroup.blocksRaycasts = false;
        }

        if (loadingBar != null)
        {
            _cachedSlider = loadingBar;
            if (_cachedSlider.fillRect != null)
            {
                _fillImage = _cachedSlider.fillRect.GetComponent<Image>();
            }

            _cachedSlider.minValue = 0f;
            _cachedSlider.maxValue = 1f;
            SetProgress(0f);
        }

        if (statusText != null)
        {
            statusText.enableWordWrapping = false;
            if (statusMessages != null && statusMessages.Length > 0)
            {
                statusText.text = statusMessages[0];
            }
        }
    }

    private void Start()
    {
        StartCoroutine(RunSplashSequence());
    }

    // Main splash flow: fade-in, animated loading bar, then async scene load
    private IEnumerator RunSplashSequence()
    {
        Coroutine fadeRoutine = null;
        if (contentCanvasGroup != null && fadeInDuration > 0f)
        {
            fadeRoutine = StartCoroutine(FadeIn());
        }
        else if (contentCanvasGroup != null)
        {
            contentCanvasGroup.alpha = 1f;
        }

        float safeDuration = Mathf.Max(0.2f, loadingDuration);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            SetProgress(eased);

            UpdateStatusText(t);
            yield return null;
        }

        SetProgress(1f);

        UpdateStatusText(1f);

        if (fadeRoutine != null)
        {
            yield return fadeRoutine;
        }

        yield return LoadNextSceneAsync();
    }

    private IEnumerator FadeIn()
    {
        float elapsed = 0f;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            contentCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }

        contentCanvasGroup.alpha = 1f;
    }

    private void SetProgress(float value)
    {
        if (_cachedSlider != null)
        {
            _cachedSlider.value = value;
        }

        if (_fillImage != null)
        {
            _fillImage.enabled = value > 0.001f;
        }
    }

    private void UpdateStatusText(float progress)
    {
        if (statusText == null || statusMessages == null || statusMessages.Length == 0)
        {
            return;
        }

        int index = Mathf.Clamp(
            Mathf.FloorToInt(progress * statusMessages.Length),
            0,
            statusMessages.Length - 1);

        if (statusText.text != statusMessages[index])
        {
            statusText.text = statusMessages[index];
        }
    }

    private IEnumerator LoadNextSceneAsync()
    {
        if (string.IsNullOrWhiteSpace(nextSceneName))
        {
            Debug.LogError("[SplashScreenController] Next scene name is empty.");
            yield break;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError(
                $"[SplashScreenController] Scene '{nextSceneName}' is not found in Build Settings. " +
                "Please add it via File > Build Settings or update Next Scene Name in the Inspector.");
            yield break;
        }

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneName);
        if (loadOp == null)
        {
            Debug.LogError($"[SplashScreenController] Failed to start loading scene '{nextSceneName}'.");
            yield break;
        }

        loadOp.allowSceneActivation = true;
        while (!loadOp.isDone)
        {
            yield return null;
        }
    }
}
