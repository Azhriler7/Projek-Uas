using System;
using System.Collections;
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

    [Header("Pages")]
    [SerializeField] private GameObject pageHomepage;
    [SerializeField] private CanvasGroup homepageGroup;
    [SerializeField] private RectTransform homepageRect;
    [SerializeField] private GameObject pagePanduan;
    [SerializeField] private CanvasGroup panduanGroup;
    [SerializeField] private RectTransform panduanRect;

    [Header("Mascot Idle & Raku 3D")]
    [SerializeField] private RectTransform mascotSlotRect;
    [SerializeField] private TMP_Text speechBubbleText;
    [SerializeField] private float bobAmplitude = 10f;
    [SerializeField] private float bobFrequency = 2.2f;
    [SerializeField] private float rakuScaleMultiplier = 8f;
    [SerializeField] private Vector3 rakuLocalOffset = new Vector3(0f, -155f, -120f);
    [SerializeField] private float rakuYaw = 180f;

    [Header("Navigation")]
    [SerializeField] private NavTab[] navTabs;
    [SerializeField] private RectTransform activeTabPill;
    [SerializeField] private Button arButton;
    [SerializeField] private Button startArCtaButton;
    [SerializeField] private string arSceneName = "03_MascotRag";

    [Header("Stats")]
    [SerializeField] private TMP_Text headerTodayPointsText;
    [SerializeField] private TMP_Text statDateText;
    [SerializeField] private TMP_Text statTodayPointsText;
    [SerializeField] private TMP_Text statTotalPointsText;

    [Header("Panduan")]
    [SerializeField] private FilterChip[] guideFilters;
    [SerializeField] private GuideCardEntry[] guideCards;
    [SerializeField] private RectTransform panduanContentRect;

    [Header("Loading")]
    [SerializeField] private GameObject loadingOverlay;
    [SerializeField] private CanvasGroup loadingCanvasGroup;
    [SerializeField] private RectTransform loadingPulseIcon;
    [SerializeField] private Slider loadingBar;
    [SerializeField] private Image loadingFillImage;
    [SerializeField] private TMP_Text loadingStatusText;

    private static readonly Color ActiveTextColor = new Color(0.082f, 0.502f, 0.239f, 1f);
    private static readonly Color InactiveTextColor = new Color(0.278f, 0.333f, 0.412f, 1f);
    private static readonly Color AccentGreen = new Color(0.086f, 0.639f, 0.290f, 1f);
    private static readonly Color FilterActiveBg = new Color(0.086f, 0.639f, 0.290f, 1f);
    private static readonly Color FilterActiveBorder = new Color(0.082f, 0.502f, 0.239f, 1f);
    private static readonly Color FilterInactiveBg = Color.white;
    private static readonly Color FilterInactiveBorder = new Color(0.886f, 0.910f, 0.941f, 1f);
    private static readonly Color FilterActiveText = Color.white;
    private int _activeTabIndex;
    private Vector2 _mascotBasePos;
    private float _bobTimer;
    private bool _isLoadingScene;
    private MascotAnimationController _menuMascotAnim;

    // Lifecycle
    private void Awake()
    {
        if (mascotSlotRect != null) _mascotBasePos = mascotSlotRect.anchoredPosition;

        if (navTabs != null)
        {
            for (int i = 0; i < navTabs.Length; i++)
            {
                int idx = i;
                if (navTabs[i].button != null)
                    navTabs[i].button.onClick.AddListener(() => SwitchTab(idx));
            }
        }

        if (arButton != null) arButton.onClick.AddListener(OpenArScene);
        if (startArCtaButton != null) startArCtaButton.onClick.AddListener(OpenArScene);

        if (guideFilters != null)
        {
            for (int i = 0; i < guideFilters.Length; i++)
            {
                string cat = guideFilters[i].category;
                if (guideFilters[i].button != null)
                    guideFilters[i].button.onClick.AddListener(() => ApplyGuideFilter(cat));
            }
        }
    }

    private void Start()
    {
        AttachRakuToMenuSlot();
        if (speechBubbleText != null && speechBubbleText.transform.parent != null)
        {
            GameObject bubbleObj = speechBubbleText.transform.parent.gameObject;
            MascotBubble.ApplySproutStyle(bubbleObj, speechBubbleText, 680f, 165f);

            RectTransform bubRt = bubbleObj.GetComponent<RectTransform>();
            if (bubRt != null)
                bubRt.anchoredPosition = new Vector2(0f, -100f); // Makin minus = makin turun mendekati Raku
        }
    }

    private void OnEnable()
    {
        RefreshStats();
        SwitchTab(0);

        MainMenuGuideController guideCtrl = FindObjectOfType<MainMenuGuideController>(true);
        if (guideCtrl != null)
            guideCtrl.ApplyTab(MainMenuGuideController.GuideTab.Aplikasi);
        else
            ApplyGuideFilter("Aplikasi");
    }

    private void Update()
    {
        UpdateMascotBobbing();
        UpdateActivePillPosition();
    }

    // Raku3DMenu
    private void AttachRakuToMenuSlot()
    {
        if (mascotSlotRect == null) return;

        Transform placeholder = mascotSlotRect.Find("MascotPlaceholder") ?? mascotSlotRect;
        bool wasNew = placeholder.Find("MascotModel") == null;

        _menuMascotAnim = MascotModelAttacher.Attach(placeholder.gameObject);

        Transform model = placeholder.Find("MascotModel");
        if (model != null)
        {
            if (wasNew)
            {
                model.localScale *= Mathf.Max(0.1f, rakuScaleMultiplier);
                placeholder.localPosition = rakuLocalOffset;
            }
            // Putar langsung di MascotModel agar tidak ditimpa MascotIdleMotion
            model.localRotation = Quaternion.Euler(0f, rakuYaw, 0f);
        }

        //if (_menuMascotAnim != null)
        //    _menuMascotAnim.SetState(MascotAnimationController.State.Wave);
    }

    // MascotBobbing
    private void UpdateMascotBobbing()
    {
        if (mascotSlotRect == null || pageHomepage == null || !pageHomepage.activeInHierarchy) return;
        _bobTimer += Time.unscaledDeltaTime * bobFrequency;
        float offsetY = Mathf.Sin(_bobTimer) * bobAmplitude;
        mascotSlotRect.anchoredPosition = new Vector2(_mascotBasePos.x, _mascotBasePos.y + offsetY);
    }

    // TabSwitching
    public void SwitchTab(int index)
    {
        _activeTabIndex = Mathf.Clamp(index, 0, 1);
        bool showHome = _activeTabIndex == 0;

        if (pageHomepage != null) pageHomepage.SetActive(showHome);
        if (pagePanduan != null) pagePanduan.SetActive(!showHome);
        if (homepageGroup != null) homepageGroup.alpha = showHome ? 1f : 0f;
        if (panduanGroup != null) panduanGroup.alpha = showHome ? 0f : 1f;

        if (navTabs != null)
        {
            for (int i = 0; i < navTabs.Length; i++)
            {
                bool isActive = i == _activeTabIndex;
                if (navTabs[i].label != null)
                {
                    navTabs[i].label.fontStyle = isActive ? FontStyles.Bold : FontStyles.Normal;
                    navTabs[i].label.color = isActive ? ActiveTextColor : InactiveTextColor;
                }
                if (navTabs[i].iconDot != null)
                    navTabs[i].iconDot.color = isActive ? AccentGreen : InactiveTextColor;
            }
        }

        if (showHome) RefreshStats();
        else ApplyGuideFilter("Aplikasi");
    }

    private void UpdateActivePillPosition()
    {
        if (activeTabPill == null || navTabs == null || _activeTabIndex >= navTabs.Length) return;
        Button targetBtn = navTabs[_activeTabIndex].button;
        if (targetBtn == null) return;

        RectTransform targetRt = targetBtn.GetComponent<RectTransform>();
        Vector3 localPos = activeTabPill.parent.InverseTransformPoint(targetRt.position);
        float targetWidth = Mathf.Max(140f, targetRt.rect.width);

        float t = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        activeTabPill.anchoredPosition = Vector2.Lerp(activeTabPill.anchoredPosition, new Vector2(localPos.x, 0f), t);
        float currentWidth = Mathf.Lerp(activeTabPill.rect.width, targetWidth, t);
        activeTabPill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, currentWidth);
    }

    // RefreshStats
    public void RefreshStats()
    {
        int todayPoints = 0;
        int totalPoints = 0;
        string dateLabel = DateTime.Now.ToString("dd MMM yyyy");

        LocalPointsManager pm = LocalPointsManager.EnsureInstance();
        if (pm != null)
        {
            pm.RefreshDate();
            todayPoints = pm.TodayPoints;
            totalPoints = pm.TotalPoints;
            dateLabel = pm.GetFormattedTodayDate();
        }

        if (headerTodayPointsText != null) headerTodayPointsText.text = $"{todayPoints} Poin";
        if (statDateText != null) statDateText.text = dateLabel;
        if (statTodayPointsText != null) statTodayPointsText.text = todayPoints.ToString();
        if (statTotalPointsText != null) statTotalPointsText.text = totalPoints.ToString();
    }

    // GuideFilter
    public void ApplyGuideFilter(string category)
    {
        if (guideFilters != null)
        {
            for (int i = 0; i < guideFilters.Length; i++)
            {
                bool active = string.Equals(guideFilters[i].category, category, StringComparison.OrdinalIgnoreCase);
                if (guideFilters[i].fillImage != null) guideFilters[i].fillImage.color = active ? FilterActiveBg : FilterInactiveBg;
                if (guideFilters[i].borderImage != null) guideFilters[i].borderImage.color = active ? FilterActiveBorder : FilterInactiveBorder;
                if (guideFilters[i].label != null)
                {
                    guideFilters[i].label.color = active ? FilterActiveText : InactiveTextColor;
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

    // OpenArScene
    public void OpenArScene()
    {
        if (_isLoadingScene) return;
        StartCoroutine(LoadArSceneRoutine());
    }

    private IEnumerator LoadArSceneRoutine()
    {
        _isLoadingScene = true;
        if (loadingOverlay != null) loadingOverlay.SetActive(true);
        if (loadingCanvasGroup != null) loadingCanvasGroup.alpha = 1f;
        if (loadingStatusText != null) loadingStatusText.text = "Membuka AR & Scan...";

        AsyncOperation op = SceneManager.LoadSceneAsync(arSceneName);
        if (op == null)
        {
            _isLoadingScene = false;
            if (loadingOverlay != null) loadingOverlay.SetActive(false);
            yield break;
        }

        while (!op.isDone)
        {
            float progress = Mathf.Clamp01(op.progress / 0.9f);
            if (loadingBar != null) loadingBar.value = progress;
            if (loadingPulseIcon != null)
            {
                float scale = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.12f;
                loadingPulseIcon.localScale = new Vector3(scale, scale, 1f);
            }
            yield return null;
        }
    }
}