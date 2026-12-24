using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuGuideController : MonoBehaviour
{
    public enum GuideTab
    {
        Aplikasi,
        Pilah
    }

    [Header("Tabs & Panels")]
    [SerializeField] private Button appTabButton;
    [SerializeField] private Button sortTabButton;
    [SerializeField] private GameObject appGuideContainer;
    [SerializeField] private GameObject sortGuideContainer;
    [SerializeField] private RectTransform rebuildRoot;

    [Header("Visual States (Optional)")]
    [SerializeField] private Image appTabBg;
    [SerializeField] private Image sortTabBg;
    [SerializeField] private Color activeColor = new Color(0.18f, 0.49f, 0.20f, 1f);
    [SerializeField] private Color inactiveColor = new Color(0.95f, 0.96f, 0.97f, 1f);
    [SerializeField] private TMP_Text appTabLabel;
    [SerializeField] private TMP_Text sortTabLabel;
    [SerializeField] private Color activeTextColor = new Color(0.95f, 0.96f, 0.97f, 1f);
    [SerializeField] private Color inactiveTextColor = new Color(0.12f, 0.15f, 0.14f, 1f);

    private GuideTab _current = GuideTab.Aplikasi;
    private bool _bound;

    // Lifecycle
    private void OnEnable()
    {
        BindTabs();
        ApplyTab(GuideTab.Aplikasi);
    }

    private void OnDisable() => UnbindTabs();
    private void OnDestroy() => UnbindTabs();

    // ListenerBinding
    private void BindTabs()
    {
        if (_bound) return;
        if (appTabButton != null) { appTabButton.onClick.RemoveListener(ShowAppGuide); appTabButton.onClick.AddListener(ShowAppGuide); }
        if (sortTabButton != null) { sortTabButton.onClick.RemoveListener(ShowSortGuide); sortTabButton.onClick.AddListener(ShowSortGuide); }
        _bound = true;
    }

    private void UnbindTabs()
    {
        if (!_bound) return;
        if (appTabButton != null) appTabButton.onClick.RemoveListener(ShowAppGuide);
        if (sortTabButton != null) sortTabButton.onClick.RemoveListener(ShowSortGuide);
        _bound = false;
    }

    // TabActions
    public void ShowAppGuide() => ApplyTab(GuideTab.Aplikasi);
    public void ShowSortGuide() => ApplyTab(GuideTab.Pilah);

    public void ApplyTab(GuideTab tab)
    {
        _current = tab;
        bool isApp = _current == GuideTab.Aplikasi;

        if (appGuideContainer != null) appGuideContainer.SetActive(isApp);
        if (sortGuideContainer != null) sortGuideContainer.SetActive(!isApp);

        if (appTabBg != null) appTabBg.color = isApp ? activeColor : inactiveColor;
        if (sortTabBg != null) sortTabBg.color = !isApp ? activeColor : inactiveColor;

        if (appTabLabel != null) appTabLabel.color = isApp ? activeTextColor : inactiveTextColor;
        if (sortTabLabel != null) sortTabLabel.color = !isApp ? activeTextColor : inactiveTextColor;

        Canvas.ForceUpdateCanvases();
        RectTransform target = rebuildRoot != null ? rebuildRoot : (transform as RectTransform);
        if (target != null) LayoutRebuilder.ForceRebuildLayoutImmediate(target);
    }
}