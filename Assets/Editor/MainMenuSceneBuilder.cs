using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MainMenuSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/02_MainMenu.unity";
    private const string SpriteFolder = "Assets/Sprites/EcoUI";
    private const string CardSpritePath = SpriteFolder + "/CoolCard.png";
    private const string CardBorderSpritePath = SpriteFolder + "/CoolCardBorder.png";
    private const string PillSpritePath = SpriteFolder + "/CoolPill.png";
    private const string PillBorderSpritePath = SpriteFolder + "/CoolPillBorder.png";
    private const string CircleSpritePath = SpriteFolder + "/CoolCircle.png";
    private const string CircleBorderSpritePath = SpriteFolder + "/CoolCircleBorder.png";

    private const float HeaderHeight = 136f;
    private const float PagesBottomPad = 210f;
    private const float SidePadding = 44f;

    private static readonly Color BgCoolBone = HexColor("#F1F3F5");
    private static readonly Color CardSurface = HexColor("#FFFFFF");
    private static readonly Color CardBorder = HexColor("#D5DCE2");
    private static readonly Color HeaderSurface = HexColor("#F8F9FA");
    private static readonly Color HeaderDivider = HexColor("#E1E6EB");
    private static readonly Color TextPrimary = HexColor("#1E2623");
    private static readonly Color TextSecondary = HexColor("#5B6662");
    private static readonly Color BadgeBgGreen = HexColor("#E7EFE9");
    private static readonly Color BadgeTextGreen = HexColor("#2F5A36");
    private static readonly Color TrackCool = HexColor("#E4E8EC");
    private static readonly Color ShadowCool = new Color(0.118f, 0.149f, 0.137f, 0.08f);

    private static readonly Color DaunMuda = HexColor("#7BAA48");
    private static readonly Color BatangTunas = HexColor("#689839");
    private static readonly Color Syal = HexColor("#528449");
    private static readonly Color LipatanSyal = HexColor("#45713B");
    private static readonly Color Ransel = HexColor("#51854D");
    private static readonly Color BelangEkor = HexColor("#594E46");
    private static readonly Color Pipi = HexColor("#FFF2DB");

    private static TMP_FontAsset _font;
    private static Sprite _cardSprite;
    private static Sprite _cardBorderSprite;
    private static Sprite _pillSprite;
    private static Sprite _pillBorderSprite;
    private static Sprite _circleSprite;
    private static Sprite _circleBorderSprite;

    // BuildMainMenuScene
    [MenuItem("Tools/EcoSort/Build 02_MainMenu")]
    public static void BuildMainMenuScene()
    {
        if (!File.Exists(ScenePath))
        {
            Debug.LogError($"[MainMenuSceneBuilder] Scene not found at '{ScenePath}'.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError($"[MainMenuSceneBuilder] Failed to open scene '{ScenePath}'.");
            return;
        }

        _font = LoadDefaultTmpFont();
        _cardSprite = EnsureRoundedRectSprite(CardSpritePath, 128, 128, 24, 0f);
        _cardBorderSprite = EnsureRoundedRectSprite(CardBorderSpritePath, 128, 128, 24, 2f);
        _pillSprite = EnsurePillSprite(PillSpritePath, 128, 64, 0f);
        _pillBorderSprite = EnsurePillSprite(PillBorderSpritePath, 128, 64, 2f);
        _circleSprite = EnsureCircleSprite(CircleSpritePath, 128, 0f);
        _circleBorderSprite = EnsureCircleSprite(CircleBorderSpritePath, 128, 3f);

        ConfigureMainCamera();
        EnsureEventSystem();
        EnsurePointsManager();

        GameObject existingCanvas = GameObject.Find("MainMenuCanvas");
        if (existingCanvas != null)
        {
            UnityEngine.Object.DestroyImmediate(existingCanvas);
        }

        GameObject canvasObj = CreateCanvasRoot();
        CreateFullStretchImage("Background", canvasObj.transform, BgCoolBone);

        GameObject safeAreaObj = CreateSafeAreaRoot(canvasObj.transform);
        RectTransform safeAreaRect = safeAreaObj.GetComponent<RectTransform>();

        TMP_Text headerPointsText = BuildTopHeader(safeAreaObj.transform);

        GameObject pagesRoot = CreateObject("PagesRoot", safeAreaObj.transform);
        RectTransform pagesRect = pagesRoot.GetComponent<RectTransform>();
        pagesRect.anchorMin = Vector2.zero;
        pagesRect.anchorMax = Vector2.one;
        pagesRect.offsetMin = new Vector2(0f, PagesBottomPad);
        pagesRect.offsetMax = new Vector2(0f, -HeaderHeight);

        (GameObject pageHomepage, CanvasGroup homeCg, RectTransform homeRt, RectTransform mascotSlotRect, TMP_Text speechBubbleText, TMP_Text statDate, TMP_Text statToday, TMP_Text statTotal, Button startArCta) =
            BuildHomepage(pagesRoot.transform);
        (GameObject pagePanduan, CanvasGroup panduanCg, RectTransform panduanRt, MainMenuController.FilterChip[] guideFilters, MainMenuController.GuideCardEntry[] guideCards, RectTransform panduanContent) =
            BuildPanduanPage(pagesRoot.transform);

        pageHomepage.SetActive(true);
        pagePanduan.SetActive(true);

        (GameObject navContainer, MainMenuController.NavTab[] navTabs, RectTransform activeTabPill, Button arButton) =
            BuildBottomNavigation(safeAreaObj.transform);
        (GameObject loadingOverlay, CanvasGroup loadingCg, RectTransform loadingIcon, Slider loadingSlider, Image loadingFill, TMP_Text loadingStatus) =
            BuildLoadingOverlay(canvasObj.transform);

        ForceRebuildHierarchy(safeAreaRect, pagesRect, homeRt, panduanRt, panduanContent, navContainer.GetComponent<RectTransform>());

        if (navTabs.Length > 0 && navTabs[0].button != null)
        {
            RectTransform homeTabRect = navTabs[0].button.GetComponent<RectTransform>();
            Vector3 localPos = activeTabPill.parent.InverseTransformPoint(homeTabRect.position);
            activeTabPill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(140f, homeTabRect.rect.width));
            activeTabPill.anchoredPosition = new Vector2(localPos.x, 0f);
        }

        pageHomepage.SetActive(true);
        pagePanduan.SetActive(false);

        WireController(
            canvasObj,
            pageHomepage, homeCg, homeRt,
            pagePanduan, panduanCg, panduanRt,
            mascotSlotRect, speechBubbleText,
            navTabs, activeTabPill, arButton,
            headerPointsText, startArCta,
            guideFilters, guideCards, panduanContent,
            statDate, statToday, statTotal,
            loadingOverlay, loadingCg, loadingIcon, loadingSlider, loadingFill, loadingStatus);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[MainMenuSceneBuilder] Built and saved 02_MainMenu.");
    }

    // ForceRebuildHierarchy
    private static void ForceRebuildHierarchy(
        RectTransform safeAreaRect,
        RectTransform pagesRect,
        RectTransform homeRt,
        RectTransform panduanRt,
        RectTransform panduanContent,
        RectTransform navRect)
    {
        Canvas.ForceUpdateCanvases();

        RebuildAllCardsUnder(homeRt);
        RebuildAllCardsUnder(panduanRt);

        if (panduanContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(panduanContent);
        if (homeRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(homeRt);
        if (panduanRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(panduanRt);
        if (pagesRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(pagesRect);
        if (navRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(navRect);
        if (safeAreaRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(safeAreaRect);

        Canvas.ForceUpdateCanvases();
    }

    private static void RebuildAllCardsUnder(RectTransform root)
    {
        if (root == null) return;
        ContentSizeFitter[] fitters = root.GetComponentsInChildren<ContentSizeFitter>(true);
        for (int i = fitters.Length - 1; i >= 0; i--)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(fitters[i].GetComponent<RectTransform>());
        }
    }

    // SceneSetup
    private static void ConfigureMainCamera()
    {
        Camera cam = Camera.main;
        if (cam == null) cam = UnityEngine.Object.FindObjectOfType<Camera>();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgCoolBone;
        }
    }

    private static void EnsureEventSystem()
    {
        EventSystem[] systems = UnityEngine.Object.FindObjectsOfType<EventSystem>(true);
        EventSystem primary;

        if (systems.Length > 0)
        {
            primary = systems[0];
            for (int i = 1; i < systems.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(systems[i].gameObject);
            }
        }
        else
        {
            primary = new GameObject("EventSystem").AddComponent<EventSystem>();
        }

        StandaloneInputModule legacy = primary.GetComponent<StandaloneInputModule>();
        if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);

        if (primary.GetComponent<InputSystemUIInputModule>() == null)
        {
            primary.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    private static void EnsurePointsManager()
    {
        if (UnityEngine.Object.FindObjectOfType<LocalPointsManager>(true) == null)
        {
            new GameObject("LocalPointsManager").AddComponent<LocalPointsManager>();
        }
    }

    private static GameObject CreateCanvasRoot()
    {
        GameObject obj = new GameObject("MainMenuCanvas", typeof(RectTransform));
        Canvas canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;

        CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        obj.AddComponent<GraphicRaycaster>();
        return obj;
    }

    private static GameObject CreateSafeAreaRoot(Transform parent)
    {
        GameObject obj = CreateFullStretchObject("SafeAreaRoot", parent);
        Type fitterType = FindTypeByName("SafeAreaFitter");
        if (fitterType != null && typeof(Component).IsAssignableFrom(fitterType))
        {
            obj.AddComponent(fitterType);
        }
        return obj;
    }

    // BuildTopHeader
    private static TMP_Text BuildTopHeader(Transform parent)
    {
        GameObject header = CreateObject("TopHeader", parent);
        RectTransform hr = header.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0f, 1f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.pivot = new Vector2(0.5f, 1f);
        hr.anchoredPosition = Vector2.zero;
        hr.sizeDelta = new Vector2(0f, HeaderHeight);

        Image bg = header.AddComponent<Image>();
        bg.color = HeaderSurface;
        bg.raycastTarget = false;

        HorizontalLayoutGroup hlg = header.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 20, 20);
        hlg.spacing = 16f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject divider = CreateObject("BottomDivider", header.transform);
        divider.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform dr = divider.GetComponent<RectTransform>();
        dr.anchorMin = Vector2.zero;
        dr.anchorMax = new Vector2(1f, 0f);
        dr.pivot = new Vector2(0.5f, 0f);
        dr.sizeDelta = new Vector2(0f, 2f);
        Image di = divider.AddComponent<Image>();
        di.color = HeaderDivider;
        di.raycastTarget = false;

        GameObject brand = CreateObject("BrandBlock", header.transform);
        brand.AddComponent<LayoutElement>().flexibleWidth = 1f;
        VerticalLayoutGroup bVlg = brand.AddComponent<VerticalLayoutGroup>();
        bVlg.spacing = 4f;
        bVlg.childAlignment = TextAnchor.MiddleLeft;
        bVlg.childControlWidth = true;
        bVlg.childControlHeight = true;
        bVlg.childForceExpandWidth = true;
        bVlg.childForceExpandHeight = false;

        TMP_Text title = CreateText("Title", brand.transform, "PILAHIN", 40f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        title.characterSpacing = 4f;
        CreateText("Subtitle", brand.transform, "Asisten Pilah Kampus", 22f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.MidlineLeft, false);

        GameObject pill = CreateObject("PointsBadge", header.transform);
        LayoutElement pillLe = pill.AddComponent<LayoutElement>();
        pillLe.preferredWidth = 180f;
        pillLe.preferredHeight = 56f;
        pillLe.minWidth = 160f;

        Image pillBg = pill.AddComponent<Image>();
        pillBg.sprite = _pillSprite;
        pillBg.type = Image.Type.Sliced;
        pillBg.pixelsPerUnitMultiplier = 64f / 56f;
        pillBg.color = BadgeBgGreen;
        pillBg.raycastTarget = false;

        TMP_Text pText = CreateText("PointsLabel", pill.transform, "0 Poin", 24f, FontStyles.Bold, BadgeTextGreen, TextAlignmentOptions.Center, false);
        StretchFull(pText.rectTransform, 14f, 0f);

        return pText;
    }

    // BuildHomepage
    private static (GameObject page, CanvasGroup cg, RectTransform rt, RectTransform mascotSlotRect, TMP_Text speechBubbleText, TMP_Text statDate, TMP_Text statToday, TMP_Text statTotal, Button startArCta)
        BuildHomepage(Transform parent)
    {
        GameObject page = CreateFullStretchObject("Page_Homepage", parent);
        CanvasGroup cg = page.AddComponent<CanvasGroup>();
        RectTransform rt = page.GetComponent<RectTransform>();

        RectTransform content = CreateVerticalScrollView("HomepageScroll", page.transform, 0f, 0f, 24f, 28, 28);

        (RectTransform mascotSlotRect, TMP_Text speechBubbleText) = BuildMascotIdleCard(content);
        (TMP_Text statDate, TMP_Text statToday, TMP_Text statTotal) = BuildStatsSummaryCard(content);

        Button ctaBtn = CreatePillButton("StartArCtaButton", content, "Mulai AR & Scan", BatangTunas, LipatanSyal, Pipi, 30f, 96f);
        LayoutElement ctaLe = ctaBtn.gameObject.AddComponent<LayoutElement>();
        ctaLe.preferredHeight = 96f;
        ctaLe.minHeight = 96f;

        return (page, cg, rt, mascotSlotRect, speechBubbleText, statDate, statToday, statTotal, ctaBtn);
    }

    // BuildMascotIdleCard
    private static (RectTransform mascotSlotRect, TMP_Text speechBubbleText) BuildMascotIdleCard(Transform parent)
    {
        GameObject card = CreateLayoutCard("MascotIdleCard", parent, CardSurface, CardBorder, 28, 16);

        GameObject stage = CreateObject("MascotStage", card.transform);
        LayoutElement stageLe = stage.AddComponent<LayoutElement>();
        stageLe.preferredHeight = 360f;
        stageLe.minHeight = 360f;

        GameObject backdrop = CreateObject("BackdropCircle", stage.transform);
        RectTransform br = backdrop.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.5f, 0.5f);
        br.anchorMax = new Vector2(0.5f, 0.5f);
        br.anchoredPosition = new Vector2(0f, -24f);
        br.sizeDelta = new Vector2(260f, 260f);
        Image bi = backdrop.AddComponent<Image>();
        bi.sprite = _circleSprite;
        bi.color = BadgeBgGreen;
        bi.raycastTarget = false;

        GameObject mascotSlot = CreateObject("MascotSlot", stage.transform);
        RectTransform slotRt = mascotSlot.GetComponent<RectTransform>();
        slotRt.anchorMin = new Vector2(0.5f, 0.5f);
        slotRt.anchorMax = new Vector2(0.5f, 0.5f);
        slotRt.anchoredPosition = new Vector2(0f, -24f);
        slotRt.sizeDelta = new Vector2(240f, 240f);

        GameObject bubble = CreateObject("SpeechBubble", stage.transform);
        RectTransform bubRt = bubble.GetComponent<RectTransform>();
        bubRt.anchorMin = new Vector2(0.5f, 1f);
        bubRt.anchorMax = new Vector2(0.5f, 1f);
        bubRt.pivot = new Vector2(0.5f, 1f);
        bubRt.anchoredPosition = new Vector2(110f, -6f);
        bubRt.sizeDelta = new Vector2(172f, 58f);

        Image bubBg = bubble.AddComponent<Image>();
        bubBg.sprite = _pillSprite;
        bubBg.type = Image.Type.Sliced;
        bubBg.pixelsPerUnitMultiplier = 64f / 58f;
        bubBg.color = CardSurface;
        bubBg.raycastTarget = false;

        AddIgnoreLayoutBorder(bubble.transform, _pillBorderSprite, BatangTunas, 64f / 58f);

        TMP_Text bubbleText = CreateText("SpeechBubbleText", bubble.transform, "Haloo", 25f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.Center, false);
        StretchFull(bubbleText.rectTransform, 16f, 0f);

        return (slotRt, bubbleText);
    }

    // BuildStatsSummaryCard
    private static (TMP_Text dateText, TMP_Text todayText, TMP_Text totalText) BuildStatsSummaryCard(Transform parent)
    {
        GameObject card = CreateLayoutCard("StatsSummaryCard", parent, CardSurface, CardBorder, 28, 18);

        TMP_Text title = CreateText("CardTitle", card.transform, "Ringkasan Poin", 26f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        GameObject row = CreateObject("MetricsRow", card.transform);
        LayoutElement rowLe = row.AddComponent<LayoutElement>();
        rowLe.preferredHeight = 128f;
        rowLe.minHeight = 128f;

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        TMP_Text dateVal = CreateMetricBox(row.transform, "Metric_Tanggal", "TANGGAL HARI INI", "-", TextPrimary, 24f);
        TMP_Text todayVal = CreateMetricBox(row.transform, "Metric_PoinHariIni", "POIN HARI INI", "0", BatangTunas, 36f);
        TMP_Text totalVal = CreateMetricBox(row.transform, "Metric_TotalPoin", "TOTAL POIN", "0", BadgeTextGreen, 36f);

        return (dateVal, todayVal, totalVal);
    }

    private static TMP_Text CreateMetricBox(Transform parent, string name, string labelStr, string valueStr, Color valueColor, float valueSize)
    {
        GameObject box = CreateObject(name, parent);
        Image bg = box.AddComponent<Image>();
        bg.sprite = _cardSprite;
        bg.type = Image.Type.Sliced;
        bg.color = BgCoolBone;
        bg.raycastTarget = false;

        AddIgnoreLayoutBorder(box.transform, _cardBorderSprite, CardBorder, 1f);

        VerticalLayoutGroup vlg = box.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 16, 16);
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TMP_Text label = CreateText("Label", box.transform, labelStr, 17f, FontStyles.Bold, TextSecondary, TextAlignmentOptions.Center, true);
        label.characterSpacing = 1f;
        TMP_Text value = CreateText("Value", box.transform, valueStr, valueSize, FontStyles.Bold, valueColor, TextAlignmentOptions.Center, false);
        value.enableAutoSizing = true;
        value.fontSizeMin = 18f;
        value.fontSizeMax = valueSize;

        return value;
    }

    // BuildPanduanPage
    private static (GameObject page, CanvasGroup cg, RectTransform rt, MainMenuController.FilterChip[] filters, MainMenuController.GuideCardEntry[] cards, RectTransform content)
        BuildPanduanPage(Transform parent)
    {
        GameObject page = CreateFullStretchObject("Page_Panduan", parent);
        CanvasGroup cg = page.AddComponent<CanvasGroup>();
        RectTransform rt = page.GetComponent<RectTransform>();

        GameObject headerBox = CreateObject("PanduanHeader", page.transform);
        RectTransform hbr = headerBox.GetComponent<RectTransform>();
        hbr.anchorMin = new Vector2(0f, 1f);
        hbr.anchorMax = new Vector2(1f, 1f);
        hbr.pivot = new Vector2(0.5f, 1f);
        hbr.anchoredPosition = Vector2.zero;
        hbr.sizeDelta = new Vector2(0f, 224f);

        VerticalLayoutGroup hVlg = headerBox.AddComponent<VerticalLayoutGroup>();
        hVlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 28, 12);
        hVlg.spacing = 12f;
        hVlg.childControlWidth = true;
        hVlg.childControlHeight = true;
        hVlg.childForceExpandWidth = true;
        hVlg.childForceExpandHeight = false;

        CreateText("SectionTitle", headerBox.transform, "Panduan Pilah", 42f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        CreateText("SectionSubtitle", headerBox.transform, "Aturan singkat & jebakan kontaminasi", 24f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.MidlineLeft, true);

        GameObject filterRow = CreateObject("FilterRow", headerBox.transform);
        LayoutElement frLe = filterRow.AddComponent<LayoutElement>();
        frLe.preferredHeight = 60f;
        frLe.minHeight = 60f;
        HorizontalLayoutGroup fHlg = filterRow.AddComponent<HorizontalLayoutGroup>();
        fHlg.spacing = 14f;
        fHlg.childAlignment = TextAnchor.MiddleCenter;
        fHlg.childControlWidth = true;
        fHlg.childControlHeight = true;
        fHlg.childForceExpandWidth = true;
        fHlg.childForceExpandHeight = false;

        var filters = new MainMenuController.FilterChip[3];
        filters[0] = CreateFilterChip(filterRow.transform, "Organik", true);
        filters[1] = CreateFilterChip(filterRow.transform, "Anorganik", false);
        filters[2] = CreateFilterChip(filterRow.transform, "B3", false);

        RectTransform content = CreateVerticalScrollView("PanduanScroll", page.transform, 228f, 0f, 20f, 14, 28);

        var items = new (string category, string badge, string title, string body, Color badgeColor, bool isTrap)[]
        {
            ("Organik", "ATURAN", "Sisa Makanan & Daun", "Masukkan sampah mudah terurai seperti sisa makanan, kulit buah, dan daun kering ke tong Organik.", BatangTunas, false),
            ("Organik", "JEBAKAN", "Pembungkus & Tusuk Gigi", "Hindari tisu basah, kantong plastik, dan tusuk gigi di dalam tong Organik karena menghambat proses kompos.", BelangEkor, true),
            ("Anorganik", "ATURAN", "Botol PET & Kaleng Bersih", "Kosongkan sisa minuman, bilas singkat, lalu remukkan agar hemat ruang di tong daur ulang Anorganik.", Ransel, false),
            ("Anorganik", "JEBAKAN", "Kemasan Berminyak", "Kemasan berlapis plastik atau berminyak sering mengontaminasi kertas daur ulang. Bersihkan atau pisahkan dulu.", BelangEkor, true),
            ("B3", "ATURAN", "Baterai & Lampu Bekas", "Kumpulkan baterai bekas, lampu neon, dan komponen elektronik kecil secara kering di drop box B3 kampus.", Syal, false),
            ("B3", "JEBAKAN", "Obat & Kemasan Aerosol", "Jangan membuang obat kadaluarsa atau kaleng bertekanan ke tong biasa karena berisiko mencemari tanah dan air.", BelangEkor, true)
        };

        var cards = new MainMenuController.GuideCardEntry[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            Color surface = item.isTrap ? Color.Lerp(CardSurface, BgCoolBone, 0.45f) : CardSurface;
            Color bodyColor = item.isTrap ? TextPrimary : TextSecondary;

            GameObject card = CreateLayoutCard($"Guide_{item.title.Replace(" ", "")}", content, surface, CardBorder, 28, 10);

            GameObject badgeRow = CreateObject("BadgeRow", card.transform);
            LayoutElement brLe = badgeRow.AddComponent<LayoutElement>();
            brLe.preferredHeight = 38f;
            brLe.minHeight = 38f;
            HorizontalLayoutGroup brHlg = badgeRow.AddComponent<HorizontalLayoutGroup>();
            brHlg.childAlignment = TextAnchor.MiddleLeft;
            brHlg.childControlWidth = false;
            brHlg.childControlHeight = false;
            brHlg.childForceExpandWidth = false;
            brHlg.childForceExpandHeight = false;

            GameObject badge = CreateObject("Badge", badgeRow.transform);
            badge.GetComponent<RectTransform>().sizeDelta = new Vector2(148f, 38f);
            Image bi = badge.AddComponent<Image>();
            bi.sprite = _pillSprite;
            bi.type = Image.Type.Sliced;
            bi.pixelsPerUnitMultiplier = 64f / 38f;
            bi.color = item.badgeColor;
            bi.raycastTarget = false;
            TMP_Text bText = CreateText("Label", badge.transform, item.badge, 19f, FontStyles.Bold, Pipi, TextAlignmentOptions.Center, false);
            bText.characterSpacing = 2f;
            StretchFull(bText.rectTransform);

            CreateText("Title", card.transform, item.title, 33f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, true);
            CreateText("Body", card.transform, item.body, 25f, FontStyles.Normal, bodyColor, TextAlignmentOptions.MidlineLeft, true);

            cards[i] = new MainMenuController.GuideCardEntry { category = item.category, cardObject = card };
        }

        return (page, cg, rt, filters, cards, content);
    }

    // BuildBottomNavigation
    private static (GameObject container, MainMenuController.NavTab[] tabs, RectTransform activePill, Button arButton)
        BuildBottomNavigation(Transform parent)
    {
        GameObject container = CreateObject("BottomNavContainer", parent);
        RectTransform cr = container.GetComponent<RectTransform>();
        cr.anchorMin = new Vector2(0.5f, 0f);
        cr.anchorMax = new Vector2(0.5f, 0f);
        cr.pivot = new Vector2(0.5f, 0f);
        cr.anchoredPosition = new Vector2(0f, 36f);
        cr.sizeDelta = new Vector2(960f, 124f);

        HorizontalLayoutGroup rootHlg = container.AddComponent<HorizontalLayoutGroup>();
        rootHlg.spacing = 24f;
        rootHlg.childAlignment = TextAnchor.MiddleCenter;
        rootHlg.childControlWidth = true;
        rootHlg.childControlHeight = true;
        rootHlg.childForceExpandWidth = false;
        rootHlg.childForceExpandHeight = false;

        GameObject dockWrap = CreateObject("NavDockWrap", container.transform);
        LayoutElement dockWrapLe = dockWrap.AddComponent<LayoutElement>();
        dockWrapLe.flexibleWidth = 1f;
        dockWrapLe.preferredHeight = 112f;
        dockWrapLe.minHeight = 112f;

        GameObject dockShadow = CreateFullStretchObject("DockShadow", dockWrap.transform);
        dockShadow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -6f);
        Image dsImg = dockShadow.AddComponent<Image>();
        dsImg.sprite = _pillSprite;
        dsImg.type = Image.Type.Sliced;
        dsImg.pixelsPerUnitMultiplier = 64f / 112f;
        dsImg.color = ShadowCool;
        dsImg.raycastTarget = false;

        GameObject dock = CreateFullStretchObject("NavDock", dockWrap.transform);
        Image dockBg = dock.AddComponent<Image>();
        dockBg.sprite = _pillSprite;
        dockBg.type = Image.Type.Sliced;
        dockBg.pixelsPerUnitMultiplier = 64f / 112f;
        dockBg.color = CardSurface;
        dockBg.raycastTarget = true;

        AddIgnoreLayoutBorder(dock.transform, _pillBorderSprite, CardBorder, 64f / 112f);

        GameObject activePill = CreateObject("ActiveTabPill", dock.transform);
        activePill.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform apr = activePill.GetComponent<RectTransform>();
        apr.anchorMin = new Vector2(0.5f, 0.5f);
        apr.anchorMax = new Vector2(0.5f, 0.5f);
        apr.pivot = new Vector2(0.5f, 0.5f);
        apr.anchoredPosition = Vector2.zero;
        apr.sizeDelta = new Vector2(280f, 84f);
        Image apImg = activePill.AddComponent<Image>();
        apImg.sprite = _pillSprite;
        apImg.type = Image.Type.Sliced;
        apImg.pixelsPerUnitMultiplier = 64f / 84f;
        apImg.color = BadgeBgGreen;
        apImg.raycastTarget = false;

        HorizontalLayoutGroup dockHlg = dock.AddComponent<HorizontalLayoutGroup>();
        dockHlg.spacing = 12f;
        dockHlg.padding = new RectOffset(14, 14, 14, 14);
        dockHlg.childAlignment = TextAnchor.MiddleCenter;
        dockHlg.childControlWidth = true;
        dockHlg.childControlHeight = true;
        dockHlg.childForceExpandWidth = true;
        dockHlg.childForceExpandHeight = false;

        var tabs = new MainMenuController.NavTab[2];
        tabs[0] = CreatePillNavTab(dock.transform, "Tab_Home", "Home", true);
        tabs[1] = CreatePillNavTab(dock.transform, "Tab_Panduan", "Panduan", false);

        GameObject arWrap = CreateObject("ArCircleWrap", container.transform);
        LayoutElement arWrapLe = arWrap.AddComponent<LayoutElement>();
        arWrapLe.preferredWidth = 124f;
        arWrapLe.minWidth = 124f;
        arWrapLe.preferredHeight = 124f;
        arWrapLe.minHeight = 124f;

        GameObject arShadow = CreateFullStretchObject("ArShadow", arWrap.transform);
        arShadow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -6f);
        Image arShImg = arShadow.AddComponent<Image>();
        arShImg.sprite = _circleSprite;
        arShImg.color = ShadowCool;
        arShImg.raycastTarget = false;

        GameObject arObj = CreateFullStretchObject("ArButton", arWrap.transform);
        Image arBg = arObj.AddComponent<Image>();
        arBg.sprite = _circleSprite;
        arBg.color = BatangTunas;
        arBg.raycastTarget = true;

        GameObject arBorder = CreateFullStretchObject("Border", arObj.transform);
        Image arBorderImg = arBorder.AddComponent<Image>();
        arBorderImg.sprite = _circleBorderSprite;
        arBorderImg.color = LipatanSyal;
        arBorderImg.raycastTarget = false;

        TMP_Text arLabel = CreateText("Label", arObj.transform, "AR", 32f, FontStyles.Bold, Pipi, TextAlignmentOptions.Center, false);
        StretchFull(arLabel.rectTransform);

        Button arBtn = arObj.AddComponent<Button>();
        arBtn.transition = Selectable.Transition.None;
        arBtn.targetGraphic = arBg;

        return (container, tabs, apr, arBtn);
    }

    private static MainMenuController.NavTab CreatePillNavTab(Transform parent, string name, string labelText, bool active)
    {
        GameObject tab = CreateObject(name, parent);
        LayoutElement le = tab.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        le.preferredHeight = 84f;
        le.minHeight = 84f;

        Image hitBg = tab.AddComponent<Image>();
        hitBg.color = new Color(1f, 1f, 1f, 0f);
        hitBg.raycastTarget = true;

        HorizontalLayoutGroup hlg = tab.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.padding = new RectOffset(12, 12, 0, 0);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject dot = CreateObject("IconDot", tab.transform);
        dot.GetComponent<RectTransform>().sizeDelta = new Vector2(12f, 12f);
        Image dotImg = dot.AddComponent<Image>();
        dotImg.sprite = _circleSprite;
        dotImg.color = active ? BatangTunas : TextSecondary;
        dotImg.raycastTarget = false;

        TMP_Text label = CreateText(
            "Label",
            tab.transform,
            labelText,
            26f,
            active ? FontStyles.Bold : FontStyles.Normal,
            active ? BadgeTextGreen : TextSecondary,
            TextAlignmentOptions.Center,
            false);
        label.rectTransform.sizeDelta = new Vector2(label.preferredWidth + 10f, 38f);

        Button btn = tab.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = hitBg;

        return new MainMenuController.NavTab
        {
            button = btn,
            label = label,
            iconDot = dotImg
        };
    }

    // BuildLoadingOverlay
    private static (GameObject overlay, CanvasGroup cg, RectTransform pulseIcon, Slider slider, Image fill, TMP_Text status)
        BuildLoadingOverlay(Transform parent)
    {
        GameObject overlay = CreateFullStretchObject("LoadingOverlay", parent);
        CanvasGroup cg = overlay.AddComponent<CanvasGroup>();
        cg.alpha = 0f;

        Image bg = overlay.AddComponent<Image>();
        bg.color = new Color(BgCoolBone.r, BgCoolBone.g, BgCoolBone.b, 0.97f);
        bg.raycastTarget = true;

        GameObject center = CreateObject("CenterContent", overlay.transform);
        RectTransform cr = center.GetComponent<RectTransform>();
        cr.anchorMin = new Vector2(0.5f, 0.5f);
        cr.anchorMax = new Vector2(0.5f, 0.5f);
        cr.sizeDelta = new Vector2(720f, 260f);

        VerticalLayoutGroup vlg = center.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 24f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        GameObject dot = CreateObject("LoadingPulseIcon", center.transform);
        RectTransform dr = dot.GetComponent<RectTransform>();
        dr.sizeDelta = new Vector2(56f, 56f);
        Image dotImg = dot.AddComponent<Image>();
        dotImg.sprite = _circleSprite;
        dotImg.color = DaunMuda;
        dotImg.raycastTarget = false;

        TMP_Text status = CreateText("LoadingStatusText", center.transform, "Membuka AR & Scan...", 32f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.Center, false);
        status.rectTransform.sizeDelta = new Vector2(640f, 44f);

        GameObject sliderObj = CreateObject("ArLoadingBar", center.transform);
        sliderObj.GetComponent<RectTransform>().sizeDelta = new Vector2(520f, 14f);

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0f;

        GameObject track = CreateFullStretchObject("Background", sliderObj.transform);
        Image trackImg = track.AddComponent<Image>();
        trackImg.sprite = _pillSprite;
        trackImg.type = Image.Type.Sliced;
        trackImg.pixelsPerUnitMultiplier = 64f / 14f;
        trackImg.color = TrackCool;
        trackImg.raycastTarget = false;

        GameObject fillArea = CreateFullStretchObject("Fill Area", sliderObj.transform);
        GameObject fill = CreateFullStretchObject("Fill", fillArea.transform);
        Image fillImg = fill.AddComponent<Image>();
        fillImg.sprite = _pillSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.pixelsPerUnitMultiplier = 64f / 14f;
        fillImg.color = DaunMuda;
        fillImg.raycastTarget = false;

        slider.fillRect = fillImg.rectTransform;
        slider.targetGraphic = fillImg;

        overlay.SetActive(false);
        return (overlay, cg, dr, slider, fillImg, status);
    }

    // WireController
    private static void WireController(
        GameObject canvasObj,
        GameObject pageHomepage, CanvasGroup homeCg, RectTransform homeRt,
        GameObject pagePanduan, CanvasGroup panduanCg, RectTransform panduanRt,
        RectTransform mascotSlotRect, TMP_Text speechBubbleText,
        MainMenuController.NavTab[] navTabs, RectTransform activeTabPill, Button arButton,
        TMP_Text headerPointsText, Button startArCta,
        MainMenuController.FilterChip[] guideFilters, MainMenuController.GuideCardEntry[] guideCards, RectTransform panduanContent,
        TMP_Text statDate, TMP_Text statToday, TMP_Text statTotal,
        GameObject loadingOverlay, CanvasGroup loadingCg, RectTransform loadingIcon, Slider loadingSlider, Image loadingFill, TMP_Text loadingStatus)
    {
        MainMenuController ctrl = canvasObj.AddComponent<MainMenuController>();
        SerializedObject so = new SerializedObject(ctrl);

        so.FindProperty("pageHomepage").objectReferenceValue = pageHomepage;
        so.FindProperty("homepageGroup").objectReferenceValue = homeCg;
        so.FindProperty("homepageRect").objectReferenceValue = homeRt;
        so.FindProperty("pagePanduan").objectReferenceValue = pagePanduan;
        so.FindProperty("panduanGroup").objectReferenceValue = panduanCg;
        so.FindProperty("panduanRect").objectReferenceValue = panduanRt;

        so.FindProperty("mascotSlotRect").objectReferenceValue = mascotSlotRect;
        so.FindProperty("speechBubbleText").objectReferenceValue = speechBubbleText;

        so.FindProperty("activeTabPill").objectReferenceValue = activeTabPill;
        so.FindProperty("arButton").objectReferenceValue = arButton;
        so.FindProperty("arSceneName").stringValue = "03_MascotRag";
        so.FindProperty("headerTodayPointsText").objectReferenceValue = headerPointsText;
        so.FindProperty("startArCtaButton").objectReferenceValue = startArCta;
        so.FindProperty("panduanContentRect").objectReferenceValue = panduanContent;

        so.FindProperty("statDateText").objectReferenceValue = statDate;
        so.FindProperty("statTodayPointsText").objectReferenceValue = statToday;
        so.FindProperty("statTotalPointsText").objectReferenceValue = statTotal;

        so.FindProperty("loadingOverlay").objectReferenceValue = loadingOverlay;
        so.FindProperty("loadingCanvasGroup").objectReferenceValue = loadingCg;
        so.FindProperty("loadingPulseIcon").objectReferenceValue = loadingIcon;
        so.FindProperty("loadingBar").objectReferenceValue = loadingSlider;
        so.FindProperty("loadingFillImage").objectReferenceValue = loadingFill;
        so.FindProperty("loadingStatusText").objectReferenceValue = loadingStatus;

        SerializedProperty navProp = so.FindProperty("navTabs");
        navProp.arraySize = navTabs.Length;
        for (int i = 0; i < navTabs.Length; i++)
        {
            SerializedProperty el = navProp.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("button").objectReferenceValue = navTabs[i].button;
            el.FindPropertyRelative("label").objectReferenceValue = navTabs[i].label;
            el.FindPropertyRelative("iconDot").objectReferenceValue = navTabs[i].iconDot;
        }

        SerializedProperty filterProp = so.FindProperty("guideFilters");
        filterProp.arraySize = guideFilters.Length;
        for (int i = 0; i < guideFilters.Length; i++)
        {
            SerializedProperty el = filterProp.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("category").stringValue = guideFilters[i].category;
            el.FindPropertyRelative("button").objectReferenceValue = guideFilters[i].button;
            el.FindPropertyRelative("fillImage").objectReferenceValue = guideFilters[i].fillImage;
            el.FindPropertyRelative("borderImage").objectReferenceValue = guideFilters[i].borderImage;
            el.FindPropertyRelative("label").objectReferenceValue = guideFilters[i].label;
        }

        SerializedProperty guideProp = so.FindProperty("guideCards");
        guideProp.arraySize = guideCards.Length;
        for (int i = 0; i < guideCards.Length; i++)
        {
            SerializedProperty el = guideProp.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("category").stringValue = guideCards[i].category;
            el.FindPropertyRelative("cardObject").objectReferenceValue = guideCards[i].cardObject;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // UIHelpers
    private static GameObject CreateLayoutCard(string name, Transform parent, Color surfaceColor, Color borderColor, int padding, float spacing)
    {
        GameObject card = CreateObject(name, parent);
        Image bg = card.AddComponent<Image>();
        bg.sprite = _cardSprite;
        bg.type = Image.Type.Sliced;
        bg.color = surfaceColor;
        bg.raycastTarget = true;

        AddIgnoreLayoutBorder(card.transform, _cardBorderSprite, borderColor, 1f);

        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(padding, padding, padding, padding);
        vlg.spacing = spacing;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return card;
    }

    private static void AddIgnoreLayoutBorder(Transform parent, Sprite borderSprite, Color borderColor, float ppuMult = 1f)
    {
        GameObject border = CreateFullStretchObject("Border", parent);
        border.AddComponent<LayoutElement>().ignoreLayout = true;
        Image bi = border.AddComponent<Image>();
        bi.sprite = borderSprite;
        bi.type = Image.Type.Sliced;
        bi.pixelsPerUnitMultiplier = ppuMult;
        bi.color = borderColor;
        bi.raycastTarget = false;
    }

    private static Button CreatePillButton(string name, Transform parent, string labelText, Color fillColor, Color borderColor, Color textColor, float fontSize, float height)
    {
        GameObject btnObj = CreateObject(name, parent);
        Image bg = btnObj.AddComponent<Image>();
        bg.sprite = _pillSprite;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 64f / height;
        bg.color = fillColor;
        bg.raycastTarget = true;

        AddIgnoreLayoutBorder(btnObj.transform, _pillBorderSprite, borderColor, 64f / height);

        TMP_Text label = CreateText("Label", btnObj.transform, labelText, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, false);
        StretchFull(label.rectTransform);

        Button btn = btnObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = bg;
        return btn;
    }

    private static MainMenuController.FilterChip CreateFilterChip(Transform parent, string category, bool active)
    {
        GameObject chip = CreateObject($"Chip_{category}", parent);
        LayoutElement le = chip.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        le.preferredHeight = 56f;
        le.minHeight = 56f;

        Image fill = chip.AddComponent<Image>();
        fill.sprite = _pillSprite;
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 64f / 56f;
        fill.color = active ? Syal : CardSurface;
        fill.raycastTarget = true;

        GameObject border = CreateFullStretchObject("Border", chip.transform);
        Image bi = border.AddComponent<Image>();
        bi.sprite = _pillBorderSprite;
        bi.type = Image.Type.Sliced;
        bi.pixelsPerUnitMultiplier = 64f / 56f;
        bi.color = active ? LipatanSyal : CardBorder;
        bi.raycastTarget = false;

        TMP_Text label = CreateText("Label", chip.transform, category, 24f, active ? FontStyles.Bold : FontStyles.Normal, active ? Pipi : TextSecondary, TextAlignmentOptions.Center, false);
        StretchFull(label.rectTransform, 10f, 0f);

        Button btn = chip.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = fill;

        return new MainMenuController.FilterChip
        {
            category = category,
            button = btn,
            fillImage = fill,
            borderImage = bi,
            label = label
        };
    }

    private static RectTransform CreateVerticalScrollView(string name, Transform parent, float topOffset, float bottomOffset, float spacing, int padTop, int padBottom)
    {
        GameObject scrollObj = CreateObject(name, parent);
        RectTransform sr = scrollObj.GetComponent<RectTransform>();
        sr.anchorMin = Vector2.zero;
        sr.anchorMax = Vector2.one;
        sr.offsetMin = new Vector2(0f, bottomOffset);
        sr.offsetMax = new Vector2(0f, -topOffset);

        ScrollRect scroll = scrollObj.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 25f;

        GameObject viewport = CreateFullStretchObject("Viewport", scrollObj.transform);
        Image vpHit = viewport.AddComponent<Image>();
        vpHit.color = new Color(1f, 1f, 1f, 0f);
        vpHit.raycastTarget = true;
        viewport.AddComponent<RectMask2D>();

        GameObject content = CreateObject("Content", viewport.transform);
        RectTransform cr = content.GetComponent<RectTransform>();
        cr.anchorMin = new Vector2(0f, 1f);
        cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(0.5f, 1f);
        cr.anchoredPosition = Vector2.zero;
        cr.sizeDelta = Vector2.zero;

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, padTop, padBottom);
        vlg.spacing = spacing;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport.GetComponent<RectTransform>();
        scroll.content = cr;
        return cr;
    }

    // SpriteGeneration
    private static TMP_FontAsset LoadDefaultTmpFont()
    {
        if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
        {
            return TMP_Settings.defaultFontAsset;
        }
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
    }

    private static Sprite EnsureRoundedRectSprite(string path, int width, int height, int radius, float strokeThickness)
    {
        EnsureFolder(SpriteFolder);
        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float r = radius;
            float halfW = (width - 1) * 0.5f;
            float halfH = (height - 1) * 0.5f;
            float innerW = halfW - r;
            float innerH = halfH - r;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - halfW) - innerW, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - halfH) - innerH, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerAlpha = Mathf.Clamp01(r - dist + 0.5f);
                    float alpha = outerAlpha;

                    if (strokeThickness > 0f)
                    {
                        float innerAlpha = Mathf.Clamp01(dist - (r - strokeThickness) + 0.5f);
                        alpha = outerAlpha * innerAlpha;
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        int slice = radius + 2;
        return ConfigureSpriteImporter(path, new Vector4(slice, slice, slice, slice));
    }

    private static Sprite EnsurePillSprite(string path, int width, int height, float strokeThickness)
    {
        EnsureFolder(SpriteFolder);
        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float radius = (height - 2) * 0.5f;
            float leftX = radius + 0.5f;
            float rightX = width - 1.5f - radius;
            float midY = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float cx = Mathf.Clamp(x, leftX, rightX);
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(cx, midY));
                    float outerAlpha = Mathf.Clamp01(radius - dist + 0.5f);
                    float alpha = outerAlpha;

                    if (strokeThickness > 0f)
                    {
                        float innerAlpha = Mathf.Clamp01(dist - (radius - strokeThickness) + 0.5f);
                        alpha = outerAlpha * innerAlpha;
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        int slice = height / 2;
        return ConfigureSpriteImporter(path, new Vector4(slice, 0f, slice, 0f));
    }

    private static Sprite EnsureCircleSprite(string path, int size, float strokeThickness)
    {
        EnsureFolder(SpriteFolder);
        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = (size - 2) * 0.5f;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float outerAlpha = Mathf.Clamp01(r - dist + 0.5f);
                    float alpha = outerAlpha;

                    if (strokeThickness > 0f)
                    {
                        float innerAlpha = Mathf.Clamp01(dist - (r - strokeThickness) + 0.5f);
                        alpha = outerAlpha * innerAlpha;
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        return ConfigureSpriteImporter(path, Vector4.zero);
    }

    private static Sprite ConfigureSpriteImporter(string path, Vector4 border)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (importer.spriteBorder != border) { importer.spriteBorder = border; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (changed) importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void EnsureFolder(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    // CoreHelpers
    private static GameObject CreateObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static GameObject CreateFullStretchObject(string name, Transform parent)
    {
        GameObject obj = CreateObject(name, parent);
        StretchFull(obj.GetComponent<RectTransform>());
        return obj;
    }

    private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    private static Image CreateFullStretchImage(string name, Transform parent, Color color)
    {
        GameObject obj = CreateFullStretchObject(name, parent);
        Image img = obj.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text CreateText(string name, Transform parent, string content, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment, bool wrap)
    {
        GameObject obj = CreateObject(name, parent);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (_font != null) tmp.font = _font;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.enableWordWrapping = wrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Type FindTypeByName(string typeName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch { continue; }
            foreach (Type t in types)
            {
                if (t.Name == typeName) return t;
            }
        }
        return null;
    }

    private static Color HexColor(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
    }
}