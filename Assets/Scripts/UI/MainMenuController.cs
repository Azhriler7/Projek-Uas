using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Serializable]
    public struct NavTab
    {
        public Button button;
        public TMP_Text label;
        public Image iconDot;
    }

    [Serializable]
    public struct FilterChip
    {
        public string category;
        public Button button;
        public Image fillImage;
        public Image borderImage;
        public TMP_Text label;
    }

    [Serializable]
    public struct GuideCardEntry
    {
        public string category;
        public GameObject cardObject;
    }

    [Serializable]
    public struct CaseChipEntry
    {
        public string caseName;
        public string targetCategory;
        public string hintMessage;
        public Button button;
    }

    [Header("Pages (3 Tabs)")]
    [SerializeField] private GameObject pageHomepage;
    [SerializeField] private CanvasGroup homepageGroup;
    [SerializeField] private RectTransform homepageRect;

    [SerializeField] private GameObject pagePanduan;
    [SerializeField] private CanvasGroup panduanGroup;
    [SerializeField] private RectTransform panduanRect;

    [SerializeField] private GameObject pageStatistik;
    [SerializeField] private CanvasGroup statistikGroup;
    [SerializeField] private RectTransform statistikRect;

    [Header("Floating Pill Bar")]
    [SerializeField] private NavTab[] navTabs;
    [SerializeField] private RectTransform activeTabPill;
    [SerializeField] private Button arButton;
    [SerializeField] private string arSceneName = "MascotRag";

    [Header("Header")]
    [SerializeField] private TMP_Text headerTodayPointsText;

    [Header("Homepage")]
    [SerializeField] private Button startArCtaButton;
    [SerializeField] private CaseChipEntry[] caseChips;
    [SerializeField] private Button[] interactiveCards;

    [Header("Panduan Filter")]
    [SerializeField] private FilterChip[] guideFilters;
    [SerializeField] private GuideCardEntry[] guideCards;
    [SerializeField] private RectTransform panduanContentRect;

    [Header("Statistik (3 Cards)")]
    [SerializeField] private TMP_Text statDateText;
    [SerializeField] private TMP_Text statTodayPointsText;
    [SerializeField] private TMP_Text statTodayCapText;
    [SerializeField] private TMP_Text statTotalPointsText;

    [Header("Feedback Toast")]
    [SerializeField] private GameObject toastBanner;
    [SerializeField] private TMP_Text toastText;
    [SerializeField] private float toastDuration = 2.2f;

    [Header("AR Loading Overlay")]
    [SerializeField] private GameObject loadingOverlay;
    [SerializeField] private CanvasGroup loadingCanvasGroup;
    [SerializeField] private RectTransform loadingPulseIcon;
    [SerializeField] private Slider loadingBar;
    [SerializeField] private Image loadingFillImage;
    [SerializeField] private TMP_Text loadingStatusText;
    [SerializeField] private float arPreloadDelay = 0.65f;

    // Cool bone theme colors
    private static readonly Color ActiveTabText = new Color(0.184f, 0.353f, 0.212f, 1f);      // #2F5A36
    private static readonly Color ActiveTabAccent = new Color(0.408f, 0.596f, 0.224f, 1f);    // #689839
    private static readonly Color InactiveTabColor = new Color(0.357f, 0.400f, 0.384f, 1f);   // #5B6662
    private static readonly Color ChipActiveFill = new Color(0.322f, 0.518f, 0.286f, 1f);     // #528449
    private static readonly Color ChipActiveBorder = new Color(0.271f, 0.443f, 0.231f, 1f);   // #45713B
    private static readonly Color ChipActiveText = new Color(1.000f, 0.949f, 0.859f, 1f);     // #FFF2DB
    private static readonly Color ChipInactiveFill = new Color(1.000f, 1.000f, 1.000f, 1f);   // #FFFFFF
    private static readonly Color ChipInactiveBorder = new Color(0.835f, 0.863f, 0.886f, 1f); // #D5DCE2
    private static readonly Color ChipInactiveText = new Color(0.357f, 0.400f, 0.384f, 1f);   // #5B6662

    private readonly Dictionary<int, Coroutine> _punchRoutines = new Dictionary<int, Coroutine>();
    private Coroutine _tabRoutine;
    private Coroutine _toastRoutine;
    private Coroutine _todayCountRoutine;
    private Coroutine _totalCountRoutine;
    private Coroutine _pulseRoutine;

    private int _currentTabIndex = -1;
    private int _pendingTodayTarget;
    private int _pendingTotalTarget;
    private float _indicatorTargetX;
    private bool _hasIndicatorTarget;
    private bool _isLoadingScene;
    private LocalPointsManager _points;

    private void Awake()
    {
        _points = LocalPointsManager.EnsureInstance();

        if (loadingOverlay != null) loadingOverlay.SetActive(false);
        if (toastBanner != null) toastBanner.SetActive(false);

        BindNavTabs();
        BindCaseChips();
        BindGuideFilters();
        BindInteractiveCards();

        if (arButton != null)
        {
            arButton.onClick.AddListener(() =>
            {
                PlayPunch(arButton.transform);
                StartArLoad();
            });
        }

        if (startArCtaButton != null)
        {
            startArCtaButton.onClick.AddListener(() =>
            {
                PlayPunch(startArCtaButton.transform);
                StartArLoad();
            });
        }

        if (_points != null)
        {
            _points.OnPointsChanged += OnPointsUpdated;
        }
    }

    private void Start()
    {
        ApplyGuideFilter("Organik");
        RefreshHeaderPoints();
        RefreshStatTexts(false);
        SelectTab(0, true);
    }

    private void Update()
    {
        if (_hasIndicatorTarget && activeTabPill != null)
        {
            UiMotionHelper.LerpAnchoredX(activeTabPill, _indicatorTargetX, 15f);
        }
    }

    private void OnDestroy()
    {
        LockStatFinalValues();
        if (_points != null)
        {
            _points.OnPointsChanged -= OnPointsUpdated;
        }
    }

    // Navigation & smooth tab transitions
    private void BindNavTabs()
    {
        if (navTabs == null) return;

        for (int i = 0; i < navTabs.Length; i++)
        {
            int idx = i;
            if (navTabs[i].button != null)
            {
                navTabs[i].button.onClick.AddListener(() =>
                {
                    PlayPunch(navTabs[idx].button.transform);
                    SelectTab(idx, false);
                });
            }
        }
    }

    private void BindInteractiveCards()
    {
        if (interactiveCards == null) return;

        for (int i = 0; i < interactiveCards.Length; i++)
        {
            Button cardBtn = interactiveCards[i];
            if (cardBtn != null)
            {
                cardBtn.onClick.AddListener(() => PlayPunch(cardBtn.transform));
            }
        }
    }

    public void SelectTab(int tabIndex, bool instant)
    {
        if (tabIndex < 0 || tabIndex > 2) return;

        bool changed = tabIndex != _currentTabIndex;
        _currentTabIndex = tabIndex;

        UpdateNavVisuals(tabIndex, instant);

        if (!changed && !instant) return;

        if (_tabRoutine != null)
        {
            StopCoroutine(_tabRoutine);
            _tabRoutine = null;
        }

        LockStatFinalValues();

        SetPageActive(pageHomepage, homepageGroup, homepageRect, tabIndex == 0);
        SetPageActive(pagePanduan, panduanGroup, panduanRect, tabIndex == 1);
        SetPageActive(pageStatistik, statistikGroup, statistikRect, tabIndex == 2);

        if (!instant)
        {
            (RectTransform activeRect, CanvasGroup activeGroup) = GetPageTransform(tabIndex);
            _tabRoutine = StartCoroutine(UiMotionHelper.TabEnter(activeRect, activeGroup, 14f, 0.16f));
        }

        if (tabIndex == 1 && panduanContentRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(panduanContentRect);
        }

        if (tabIndex == 2)
        {
            if (_points != null) _points.RefreshDate();
            RefreshStatTexts(!instant);
        }
    }

    private void SetPageActive(GameObject page, CanvasGroup group, RectTransform rect, bool active)
    {
        if (page != null) page.SetActive(active);
        if (group != null)
        {
            group.alpha = active ? 1f : 0f;
            group.interactable = active;
            group.blocksRaycasts = active;
        }
        if (rect != null)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0f);
        }
    }

    private (RectTransform rect, CanvasGroup group) GetPageTransform(int index)
    {
        switch (index)
        {
            case 0: return (homepageRect, homepageGroup);
            case 1: return (panduanRect, panduanGroup);
            case 2: return (statistikRect, statistikGroup);
            default: return (null, null);
        }
    }

    private void UpdateNavVisuals(int activeIndex, bool instant)
    {
        if (navTabs == null) return;

        for (int i = 0; i < navTabs.Length; i++)
        {
            bool active = i == activeIndex;
            if (navTabs[i].label != null)
            {
                navTabs[i].label.enableWordWrapping = false;
                navTabs[i].label.color = active ? ActiveTabText : InactiveTabColor;
                navTabs[i].label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
            }
            if (navTabs[i].iconDot != null)
            {
                navTabs[i].iconDot.color = active ? ActiveTabAccent : InactiveTabColor;
            }
        }

        if (activeTabPill != null && activeIndex >= 0 && activeIndex < navTabs.Length && navTabs[activeIndex].button != null)
        {
            Canvas.ForceUpdateCanvases();
            RectTransform tabRect = navTabs[activeIndex].button.GetComponent<RectTransform>();
            Vector3 localPos = activeTabPill.parent.InverseTransformPoint(tabRect.position);
            _indicatorTargetX = localPos.x;
            _hasIndicatorTarget = true;

            activeTabPill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(120f, tabRect.rect.width));
            if (instant)
            {
                activeTabPill.anchoredPosition = new Vector2(_indicatorTargetX, activeTabPill.anchoredPosition.y);
            }
        }
    }

    // Homepage ambiguous case chips
    private void BindCaseChips()
    {
        if (caseChips == null) return;

        for (int i = 0; i < caseChips.Length; i++)
        {
            CaseChipEntry entry = caseChips[i];
            if (entry.button != null)
            {
                entry.button.onClick.AddListener(() =>
                {
                    PlayPunch(entry.button.transform);
                    SelectTab(1, false);
                    ApplyGuideFilter(entry.targetCategory);
                    if (!string.IsNullOrEmpty(entry.hintMessage))
                    {
                        ShowToast(entry.hintMessage);
                    }
                });
            }
        }
    }

    // Panduan category filter
    private void BindGuideFilters()
    {
        if (guideFilters == null) return;

        for (int i = 0; i < guideFilters.Length; i++)
        {
            FilterChip chip = guideFilters[i];
            if (chip.button != null)
            {
                chip.button.onClick.AddListener(() =>
                {
                    PlayPunch(chip.button.transform);
                    ApplyGuideFilter(chip.category);
                });
            }
        }
    }

    public void ApplyGuideFilter(string category)
    {
        if (guideFilters != null)
        {
            for (int i = 0; i < guideFilters.Length; i++)
            {
                bool active = string.Equals(guideFilters[i].category, category, StringComparison.OrdinalIgnoreCase);
                if (guideFilters[i].fillImage != null)
                {
                    guideFilters[i].fillImage.color = active ? ChipActiveFill : ChipInactiveFill;
                }
                if (guideFilters[i].borderImage != null)
                {
                    guideFilters[i].borderImage.color = active ? ChipActiveBorder : ChipInactiveBorder;
                }
                if (guideFilters[i].label != null)
                {
                    guideFilters[i].label.enableWordWrapping = false;
                    guideFilters[i].label.color = active ? ChipActiveText : ChipInactiveText;
                    guideFilters[i].label.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                }
            }
        }

        if (guideCards != null)
        {
            for (int i = 0; i < guideCards.Length; i++)
            {
                if (guideCards[i].cardObject != null)
                {
                    bool visible = string.Equals(guideCards[i].category, category, StringComparison.OrdinalIgnoreCase);
                    guideCards[i].cardObject.SetActive(visible);
                }
            }
        }

        if (panduanContentRect != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(panduanContentRect);
        }
    }

    // Local points sync & Statistik count-up
    private void OnPointsUpdated()
    {
        RefreshHeaderPoints();
        if (_currentTabIndex == 2)
        {
            RefreshStatTexts(true);
        }
    }

    private void RefreshHeaderPoints()
    {
        if (headerTodayPointsText == null || _points == null) return;
        headerTodayPointsText.enableWordWrapping = false;
        headerTodayPointsText.text = $"{_points.TodayPoints} Poin";
    }

    private void RefreshStatTexts(bool animate)
    {
        if (_points == null) return;

        if (statDateText != null)
        {
            statDateText.text = _points.GetFormattedTodayDate();
        }
        if (statTodayCapText != null)
        {
            statTodayCapText.text = $"Batas harian: {_points.DailyCap} poin";
        }

        _pendingTodayTarget = _points.TodayPoints;
        _pendingTotalTarget = _points.TotalPoints;

        LockStatFinalValues();

        if (animate && gameObject.activeInHierarchy)
        {
            _todayCountRoutine = StartCoroutine(UiMotionHelper.CountUp(statTodayPointsText, _pendingTodayTarget, 0.32f));
            _totalCountRoutine = StartCoroutine(UiMotionHelper.CountUp(statTotalPointsText, _pendingTotalTarget, 0.38f));
        }
        else
        {
            if (statTodayPointsText != null) statTodayPointsText.text = _pendingTodayTarget.ToString();
            if (statTotalPointsText != null) statTotalPointsText.text = _pendingTotalTarget.ToString();
        }
    }

    private void LockStatFinalValues()
    {
        if (_todayCountRoutine != null)
        {
            StopCoroutine(_todayCountRoutine);
            _todayCountRoutine = null;
            if (statTodayPointsText != null) statTodayPointsText.text = _pendingTodayTarget.ToString();
        }
        if (_totalCountRoutine != null)
        {
            StopCoroutine(_totalCountRoutine);
            _totalCountRoutine = null;
            if (statTotalPointsText != null) statTotalPointsText.text = _pendingTotalTarget.ToString();
        }
    }

    // Press feedback helper
    private void PlayPunch(Transform target)
    {
        if (target == null) return;

        int key = target.GetInstanceID();
        if (_punchRoutines.TryGetValue(key, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
            target.localScale = Vector3.one;
        }

        _punchRoutines[key] = StartCoroutine(UiMotionHelper.PunchScale(target, 0.96f, 0.14f));
    }

    // Toast feedback
    private void ShowToast(string message)
    {
        if (toastBanner == null || toastText == null) return;

        if (_toastRoutine != null) StopCoroutine(_toastRoutine);
        toastText.enableWordWrapping = false;
        toastText.text = message;
        _toastRoutine = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        toastBanner.SetActive(true);
        yield return new WaitForSecondsRealtime(toastDuration);
        toastBanner.SetActive(false);
        _toastRoutine = null;
    }

    // Async AR scene transition with LoadingOverlay
    private void StartArLoad()
    {
        if (_isLoadingScene) return;
        StartCoroutine(LoadArSceneRoutine());
    }

    private IEnumerator LoadArSceneRoutine()
    {
        _isLoadingScene = true;

        if (loadingOverlay != null) loadingOverlay.SetActive(true);
        if (loadingCanvasGroup != null)
        {
            loadingCanvasGroup.alpha = 0f;
            loadingCanvasGroup.interactable = true;
            loadingCanvasGroup.blocksRaycasts = true;
        }
        if (loadingStatusText != null)
        {
            loadingStatusText.enableWordWrapping = false;
            loadingStatusText.text = "Membuka AR & Scan...";
        }

        SetLoadingProgress(0f);

        if (_pulseRoutine != null) StopCoroutine(_pulseRoutine);
        if (loadingPulseIcon != null)
        {
            _pulseRoutine = StartCoroutine(UiMotionHelper.PulseLoop(loadingPulseIcon, 0.9f, 1.08f, 3.6f));
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.25f, arPreloadDelay);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (loadingCanvasGroup != null)
            {
                loadingCanvasGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.2f));
            }
            SetLoadingProgress(t * 0.72f);
            yield return null;
        }

        if (loadingCanvasGroup != null) loadingCanvasGroup.alpha = 1f;

        if (string.IsNullOrWhiteSpace(arSceneName) || !Application.CanStreamedLevelBeLoaded(arSceneName))
        {
            Debug.LogError(
                $"[MainMenuController] Scene '{arSceneName}' is not found in Build Settings. " +
                "Please add it via File > Build Settings or update Ar Scene Name in the Inspector.");

            StopLoadingPulse();
            if (loadingOverlay != null) loadingOverlay.SetActive(false);
            _isLoadingScene = false;
            ShowToast($"Scene '{arSceneName}' belum terdaftar");
            yield break;
        }

        AsyncOperation op = SceneManager.LoadSceneAsync(arSceneName);
        if (op == null)
        {
            StopLoadingPulse();
            if (loadingOverlay != null) loadingOverlay.SetActive(false);
            _isLoadingScene = false;
            yield break;
        }

        while (!op.isDone)
        {
            float progress = 0.72f + Mathf.Clamp01(op.progress / 0.9f) * 0.28f;
            SetLoadingProgress(progress);
            yield return null;
        }
    }

    private void StopLoadingPulse()
    {
        if (_pulseRoutine != null)
        {
            StopCoroutine(_pulseRoutine);
            _pulseRoutine = null;
        }
        if (loadingPulseIcon != null)
        {
            loadingPulseIcon.localScale = Vector3.one;
        }
    }

    private void SetLoadingProgress(float value)
    {
        if (loadingBar != null)
        {
            loadingBar.minValue = 0f;
            loadingBar.maxValue = 1f;
            loadingBar.value = value;
        }
        if (loadingFillImage != null)
        {
            loadingFillImage.enabled = value > 0.001f;
        }
    }
}
