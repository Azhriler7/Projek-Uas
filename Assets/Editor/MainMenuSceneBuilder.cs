using System;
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
    private const string MascotPrefabPath = "Assets/Prefabs/MascotPlaceholder.prefab";
    private const string SpriteFolder = "Assets/Sprites/EcoUI";
    private const string CardSpritePath = SpriteFolder + "/CoolCard.png";
    private const string CardBorderSpritePath = SpriteFolder + "/CoolCardBorder.png";
    private const string PillSpritePath = SpriteFolder + "/CoolPill.png";
    private const string PillBorderSpritePath = SpriteFolder + "/CoolPillBorder.png";
    private const string CircleSpritePath = SpriteFolder + "/CoolCircle.png";
    private const string CircleBorderSpritePath = SpriteFolder + "/CoolCircleBorder.png";

    private const float HeaderHeight = 136f;
    private const float PagesBottomPad = 196f;
    private const float SidePadding = 48f;

    private static readonly Color BgSurface = HexColor("#F8FAFC");
    private static readonly Color CardSurface = HexColor("#FFFFFF");
    private static readonly Color CardBorder = HexColor("#E2E8F0");
    private static readonly Color HeaderSurface = HexColor("#FFFFFF");
    private static readonly Color HeaderDivider = HexColor("#E2E8F0");
    private static readonly Color TextPrimary = HexColor("#0F172A");
    private static readonly Color TextSecondary = HexColor("#475569");
    private static readonly Color BadgeBgGreen = HexColor("#DCFCE7");
    private static readonly Color BadgeTextGreen = HexColor("#15803D");
    private static readonly Color TrackCool = HexColor("#E2E8F0");
    private static readonly Color AccentGreen = HexColor("#16A34A");
    private static readonly Color AccentGreenDark = HexColor("#15803D");
    private static readonly Color PureWhite = HexColor("#FFFFFF");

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
            Debug.LogError($"[MainMenuSceneBuilder] Scene tidak ditemukan: '{ScenePath}'.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) return;

        _font = LoadDefaultTmpFont();
        _cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath);
        _cardBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardBorderSpritePath);
        _pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillSpritePath);
        _pillBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillBorderSpritePath);
        _circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath);
        _circleBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CircleBorderSpritePath);

        Camera mainCam = ConfigureMainCamera();
        EnsureEventSystem();
        EnsurePointsManager();

        GameObject existingCanvas = GameObject.Find("MainMenuCanvas");
        if (existingCanvas != null) UnityEngine.Object.DestroyImmediate(existingCanvas);

        GameObject canvasObj = CreateCanvasRoot(mainCam);
        CreateFullStretchImage("Background", canvasObj.transform, BgSurface);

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

        EnsurePanduanInitialState(guideCards, panduanContent);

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

        Debug.Log("[MainMenuSceneBuilder] 02_MainMenu rebuild selesai (Clean Emerald + Full Mascot Card + AR FAB + Panduan Padding).");
    }

    // BuildTopHeader
    private static TMP_Text BuildTopHeader(Transform parent)
    {
        GameObject header = CreateObject("TopHeader", parent);
        RectTransform hr = header.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0f, 1f); hr.anchorMax = new Vector2(1f, 1f); hr.pivot = new Vector2(0.5f, 1f);
        hr.sizeDelta = new Vector2(0f, HeaderHeight);
        header.AddComponent<Image>().color = HeaderSurface;

        HorizontalLayoutGroup hlg = header.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 22, 22);
        hlg.spacing = 16f; hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true; hlg.childControlHeight = true;

        GameObject divider = CreateObject("BottomDivider", header.transform);
        divider.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform dr = divider.GetComponent<RectTransform>();
        dr.anchorMin = Vector2.zero; dr.anchorMax = new Vector2(1f, 0f); dr.pivot = new Vector2(0.5f, 0f);
        dr.sizeDelta = new Vector2(0f, 2f);
        divider.AddComponent<Image>().color = HeaderDivider;

        GameObject brand = CreateObject("BrandBlock", header.transform);
        brand.AddComponent<LayoutElement>().flexibleWidth = 1f;
        VerticalLayoutGroup bVlg = brand.AddComponent<VerticalLayoutGroup>();
        bVlg.spacing = 4f; bVlg.childAlignment = TextAnchor.MiddleLeft; bVlg.childControlWidth = true; bVlg.childControlHeight = true;
        TMP_Text title = CreateText("Title", brand.transform, "RAKU", 40f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        title.characterSpacing = 4f;
        CreateText("Subtitle", brand.transform, "Asisten Pilah Kampus", 22f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.MidlineLeft, false);

        GameObject pill = CreateObject("PointsBadge", header.transform);
        LayoutElement pillLe = pill.AddComponent<LayoutElement>(); pillLe.preferredWidth = 188f; pillLe.preferredHeight = 56f;
        Image pillBg = pill.AddComponent<Image>(); pillBg.sprite = _pillSprite; pillBg.type = Image.Type.Sliced;
        pillBg.pixelsPerUnitMultiplier = 64f / 56f; pillBg.color = BadgeBgGreen;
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

        VerticalLayoutGroup vlg = page.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 20, 16);
        vlg.spacing = 20f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        (TMP_Text statDate, TMP_Text statToday, TMP_Text statTotal) = BuildStatsSummaryCard(page.transform);
        (RectTransform mascotSlotRect, TMP_Text speechBubbleText) = BuildExpandedMascotCard(page.transform);

        return (page, cg, rt, mascotSlotRect, speechBubbleText, statDate, statToday, statTotal, null);
    }

    // BuildExpandedMascotCard
    private static (RectTransform mascotSlotRect, TMP_Text speechBubbleText) BuildExpandedMascotCard(Transform parent)
    {
        GameObject card = CreateObject("MascotIdleCard", parent);
        LayoutElement cardLe = card.AddComponent<LayoutElement>();
        cardLe.flexibleHeight = 1f;
        cardLe.minHeight = 480f;

        Image bg = card.AddComponent<Image>();
        bg.sprite = _cardSprite; bg.type = Image.Type.Sliced; bg.color = CardSurface;
        AddIgnoreLayoutBorder(card.transform, _cardBorderSprite, CardBorder, 1f);

        GameObject bubble = CreateObject("SpeechBubble", card.transform);
        RectTransform bubRt = bubble.GetComponent<RectTransform>();
        bubRt.anchorMin = new Vector2(0.5f, 1f);
        bubRt.anchorMax = new Vector2(0.5f, 1f);
        bubRt.pivot = new Vector2(0.5f, 1f);
        bubRt.anchoredPosition = new Vector2(0f, -34f);
        bubRt.sizeDelta = new Vector2(820f, 178f);

        Image bubBg = bubble.AddComponent<Image>();
        bubBg.sprite = _pillSprite; bubBg.type = Image.Type.Sliced; bubBg.pixelsPerUnitMultiplier = 64f / 132f;
        bubBg.color = BgSurface;
        AddIgnoreLayoutBorder(bubble.transform, _pillBorderSprite, CardBorder, 64f / 132f);

        TMP_Text bubbleText = CreateText("SpeechBubbleText", bubble.transform, "Haloo, aku Raku! Cek poin harianmu lalu tekan tombol AR untuk mulai pilah sampah.", 24f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.Center, true);
        StretchFull(bubbleText.rectTransform, 36f, 14f);

        Button bubbleBtn = bubble.AddComponent<Button>();
        bubbleBtn.transition = Selectable.Transition.None;
        bubbleBtn.targetGraphic = bubBg;

        MascotIdleBubbleWaves waves = bubble.AddComponent<MascotIdleBubbleWaves>();
        SerializedObject wso = new SerializedObject(waves);
        wso.FindProperty("bubbleRoot").objectReferenceValue = bubble;
        wso.FindProperty("bubbleText").objectReferenceValue = bubbleText;
        wso.FindProperty("clickTargetButton").objectReferenceValue = bubbleBtn;
        wso.ApplyModifiedPropertiesWithoutUndo();

        GameObject backdrop = CreateObject("BackdropCircle", card.transform);
        RectTransform br = backdrop.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.5f, 0.41f); br.anchorMax = new Vector2(0.5f, 0.41f);
        br.sizeDelta = new Vector2(540f, 540f);
        Image bi = backdrop.AddComponent<Image>(); bi.sprite = _circleSprite; bi.color = BadgeBgGreen; bi.raycastTarget = false;
        backdrop.transform.SetAsFirstSibling();

        GameObject mascotSlot = CreateObject("MascotSlot", card.transform);
        RectTransform slotRt = mascotSlot.GetComponent<RectTransform>();
        slotRt.anchorMin = new Vector2(0.5f, 0.41f); slotRt.anchorMax = new Vector2(0.5f, 0.41f);
        slotRt.sizeDelta = new Vector2(540f, 540f);
        mascotSlot.transform.SetAsLastSibling();

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MascotPrefabPath);
        if (prefab != null)
        {
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, mascotSlot.transform);
            rig.name = "MascotPlaceholder";
            rig.transform.localPosition = new Vector3(0f, -155f, -120f);
            rig.transform.localRotation = Quaternion.identity;
            rig.transform.localScale = Vector3.one * 260f;
            if (rig.GetComponent<MascotIdleMotion>() == null) rig.AddComponent<MascotIdleMotion>();
            rig.SetActive(true);
        }

        return (slotRt, bubbleText);
    }

    // BuildStatsSummaryCard
    private static (TMP_Text dateText, TMP_Text todayText, TMP_Text totalText) BuildStatsSummaryCard(Transform parent)
    {
        GameObject card = CreateObject("StatsSummaryCard", parent);
        LayoutElement cardLe = card.AddComponent<LayoutElement>();
        cardLe.preferredHeight = 216f;
        cardLe.minHeight = 216f;
        cardLe.flexibleHeight = 0f;

        Image bg = card.AddComponent<Image>();
        bg.sprite = _cardSprite; bg.type = Image.Type.Sliced; bg.color = CardSurface;
        AddIgnoreLayoutBorder(card.transform, _cardBorderSprite, CardBorder, 1f);

        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 28, 24, 24);
        vlg.spacing = 14f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TMP_Text title = CreateText("CardTitle", card.transform, "Ringkasan Poin", 26f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        GameObject row = CreateObject("MetricsRow", card.transform);
        row.AddComponent<LayoutElement>().preferredHeight = 118f;
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f; hlg.childAlignment = TextAnchor.MiddleCenter; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true;

        TMP_Text dateVal = CreateMetricBox(row.transform, "Metric_Tanggal", "TANGGAL HARI INI", "-", TextPrimary, 23f);
        TMP_Text todayVal = CreateMetricBox(row.transform, "Metric_PoinHariIni", "POIN HARI INI", "0", AccentGreen, 34f);
        TMP_Text totalVal = CreateMetricBox(row.transform, "Metric_TotalPoin", "TOTAL POIN", "0", BadgeTextGreen, 34f);
        return (dateVal, todayVal, totalVal);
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
        hbr.anchorMin = new Vector2(0f, 1f); hbr.anchorMax = new Vector2(1f, 1f); hbr.pivot = new Vector2(0.5f, 1f);
        hbr.sizeDelta = new Vector2(0f, 236f);

        VerticalLayoutGroup hVlg = headerBox.AddComponent<VerticalLayoutGroup>();
        hVlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 24, 14); hVlg.spacing = 14f;
        hVlg.childControlWidth = true; hVlg.childControlHeight = true; hVlg.childForceExpandWidth = true;

        CreateText("SectionTitle", headerBox.transform, "Panduan", 42f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, false);
        CreateText("SectionSubtitle", headerBox.transform, "Cara pakai aplikasi dan ringkasan pilah sampah", 24f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.MidlineLeft, true);

        GameObject filterRow = CreateObject("FilterRow", headerBox.transform);
        filterRow.AddComponent<LayoutElement>().preferredHeight = 60f;
        HorizontalLayoutGroup fHlg = filterRow.AddComponent<HorizontalLayoutGroup>();
        fHlg.spacing = 16f; fHlg.childAlignment = TextAnchor.MiddleCenter; fHlg.childControlWidth = true; fHlg.childControlHeight = true; fHlg.childForceExpandWidth = true;

        var filters = new MainMenuController.FilterChip[2];
        filters[0] = CreateFilterChip(filterRow.transform, "Aplikasi", true);
        filters[1] = CreateFilterChip(filterRow.transform, "Pilah", false);

        RectTransform content = CreateVerticalScrollView("PanduanScroll", page.transform, 240f, 0f, 28f, 20, 44);

        var items = new (string category, string title, string body)[]
        {
            ("Aplikasi", "1. Menu Utama & Poin Harian", "Pantau tanggal hari ini, poin harian, dan total poin di kartu ringkasan atas. Ketuk tombol AR bulat di kanan bawah untuk membuka kamera."),
            ("Aplikasi", "2. Raku Chat & Spawn Maskot", "Tanyakan pertanyaan pilah sampah lewat kolom chat bawah. Gunakan tombol Spawn Maskot untuk memunculkan atau menyembunyikan Raku di depan kamera."),
            ("Aplikasi", "3. Scan Sampah Otomatis", "Ketuk Mode Scan untuk meluaskan layar kamera, lalu tekan Mulai Scan. Setiap hasil scan dan balasan chat yang valid memberi poin harian."),
            ("Pilah", "Organik", "Sisa makanan, kulit buah, dan daun kering masuk ke tong Organik agar mudah terurai menjadi kompos."),
            ("Pilah", "Anorganik", "Botol plastik PET, kaleng, dan kertas bersih masuk ke tong Anorganik. Untuk cup kopi berlapis plastik dan kardus berminyak, kosongkan dan pisahkan bagian yang terkontaminasi."),
            ("Pilah", "B3 (Bahan Berbahaya & Beracun)", "Baterai bekas, lampu neon, kemasan aerosol, dan komponen elektronik kecil wajib masuk ke drop box B3 kampus.")
        };

        var cards = new MainMenuController.GuideCardEntry[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            GameObject card = CreateLayoutCard($"Guide_{i + 1}", content, CardSurface, CardBorder, 40, 18);
            CreateText("Title", card.transform, item.title, 30f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.MidlineLeft, true);
            TMP_Text bodyTxt = CreateText("Body", card.transform, item.body, 24f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.MidlineLeft, true);
            bodyTxt.lineSpacing = 12f;
            cards[i] = new MainMenuController.GuideCardEntry { category = item.category, cardObject = card };
        }

        MainMenuGuideController guideCtrl = page.AddComponent<MainMenuGuideController>();
        SerializedObject gso = new SerializedObject(guideCtrl);
        gso.FindProperty("appTabButton").objectReferenceValue = filters[0].button;
        gso.FindProperty("sortTabButton").objectReferenceValue = filters[1].button;
        gso.FindProperty("appTabBg").objectReferenceValue = filters[0].fillImage;
        gso.FindProperty("sortTabBg").objectReferenceValue = filters[1].fillImage;
        gso.FindProperty("appTabLabel").objectReferenceValue = filters[0].label;
        gso.FindProperty("sortTabLabel").objectReferenceValue = filters[1].label;
        gso.FindProperty("rebuildRoot").objectReferenceValue = content;
        gso.ApplyModifiedPropertiesWithoutUndo();

        return (page, cg, rt, filters, cards, content);
    }

    private static void EnsurePanduanInitialState(MainMenuController.GuideCardEntry[] cards, RectTransform content)
    {
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i].cardObject != null)
            {
                bool isApp = string.Equals(cards[i].category, "Aplikasi", StringComparison.OrdinalIgnoreCase);
                cards[i].cardObject.SetActive(isApp);
            }
        }
        if (content != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }
    }

    // BuildBottomNavigation
    private static (GameObject container, MainMenuController.NavTab[] tabs, RectTransform activePill, Button arButton) BuildBottomNavigation(Transform parent)
    {
        GameObject container = CreateObject("BottomNavContainer", parent);
        RectTransform cr = container.GetComponent<RectTransform>();
        cr.anchorMin = new Vector2(0f, 0f); cr.anchorMax = new Vector2(1f, 0f); cr.pivot = new Vector2(0.5f, 0f);
        cr.offsetMin = new Vector2(SidePadding, 28f); cr.offsetMax = new Vector2(-SidePadding, 168f);

        HorizontalLayoutGroup rootHlg = container.AddComponent<HorizontalLayoutGroup>();
        rootHlg.spacing = 22f; rootHlg.childAlignment = TextAnchor.MiddleCenter;
        rootHlg.childControlWidth = true; rootHlg.childControlHeight = true; rootHlg.childForceExpandWidth = false;

        GameObject dockWrap = CreateObject("NavDockWrap", container.transform);
        LayoutElement dwLe = dockWrap.AddComponent<LayoutElement>(); dwLe.flexibleWidth = 1f; dwLe.preferredHeight = 108f;
        GameObject dock = CreateFullStretchObject("NavDock", dockWrap.transform);
        Image dockBg = dock.AddComponent<Image>(); dockBg.sprite = _pillSprite; dockBg.type = Image.Type.Sliced; dockBg.pixelsPerUnitMultiplier = 64f / 108f; dockBg.color = CardSurface;
        AddIgnoreLayoutBorder(dock.transform, _pillBorderSprite, CardBorder, 64f / 108f);

        GameObject activePill = CreateObject("ActiveTabPill", dock.transform);
        activePill.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform apr = activePill.GetComponent<RectTransform>(); apr.sizeDelta = new Vector2(260f, 80f);
        Image apImg = activePill.AddComponent<Image>(); apImg.sprite = _pillSprite; apImg.type = Image.Type.Sliced; apImg.pixelsPerUnitMultiplier = 64f / 80f; apImg.color = BadgeBgGreen;

        HorizontalLayoutGroup dockHlg = dock.AddComponent<HorizontalLayoutGroup>();
        dockHlg.spacing = 12f; dockHlg.padding = new RectOffset(16, 16, 14, 14); dockHlg.childAlignment = TextAnchor.MiddleCenter;
        dockHlg.childControlWidth = true; dockHlg.childControlHeight = true; dockHlg.childForceExpandWidth = true;

        var tabs = new MainMenuController.NavTab[2];
        tabs[0] = CreatePillNavTab(dock.transform, "Tab_Home", "Home", true);
        tabs[1] = CreatePillNavTab(dock.transform, "Tab_Panduan", "Panduan", false);

        GameObject arWrap = CreateObject("ArCircleWrap", container.transform);
        LayoutElement arLe = arWrap.AddComponent<LayoutElement>(); arLe.preferredWidth = 136f; arLe.minWidth = 136f; arLe.preferredHeight = 136f;

        GameObject arHalo = CreateObject("Halo", arWrap.transform);
        RectTransform hr = arHalo.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0.5f, 0.5f); hr.anchorMax = new Vector2(0.5f, 0.5f);
        hr.sizeDelta = new Vector2(156f, 156f);
        Image haloImg = arHalo.AddComponent<Image>();
        haloImg.sprite = _circleSprite;
        haloImg.color = new Color(BadgeBgGreen.r, BadgeBgGreen.g, BadgeBgGreen.b, 0.92f);
        haloImg.raycastTarget = false;

        GameObject arObj = CreateFullStretchObject("ArButton", arWrap.transform);
        Image arBg = arObj.AddComponent<Image>(); arBg.sprite = _circleSprite; arBg.color = AccentGreen;
        GameObject arBorder = CreateFullStretchObject("Border", arObj.transform);
        Image abImg = arBorder.AddComponent<Image>(); abImg.sprite = _circleBorderSprite; abImg.color = PureWhite; abImg.raycastTarget = false;

        TMP_Text arLabel = CreateText("Label", arObj.transform, "AR\n<size=18>SCAN</size>", 34f, FontStyles.Bold, PureWhite, TextAlignmentOptions.Center, false);
        arLabel.lineSpacing = -10f;
        StretchFull(arLabel.rectTransform);

        Button arBtn = arObj.AddComponent<Button>(); arBtn.transition = Selectable.Transition.None; arBtn.targetGraphic = arBg;

        return (container, tabs, apr, arBtn);
    }

    // CoreHelpers
    private static void ForceRebuildHierarchy(RectTransform safeAreaRect, RectTransform pagesRect, RectTransform homeRt, RectTransform panduanRt, RectTransform panduanContent, RectTransform navRect)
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
        for (int i = fitters.Length - 1; i >= 0; i--) LayoutRebuilder.ForceRebuildLayoutImmediate(fitters[i].GetComponent<RectTransform>());
    }

    private static Camera ConfigureMainCamera()
    {
        Camera cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgSurface;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1000f;
        }
        return cam;
    }

    private static void EnsureEventSystem()
    {
        EventSystem[] systems = UnityEngine.Object.FindObjectsOfType<EventSystem>(true);
        EventSystem primary = systems.Length > 0 ? systems[0] : new GameObject("EventSystem").AddComponent<EventSystem>();
        for (int i = 1; i < systems.Length; i++) UnityEngine.Object.DestroyImmediate(systems[i].gameObject);
        StandaloneInputModule legacy = primary.GetComponent<StandaloneInputModule>();
        if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
        if (primary.GetComponent<InputSystemUIInputModule>() == null) primary.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    private static void EnsurePointsManager()
    {
        if (UnityEngine.Object.FindObjectOfType<LocalPointsManager>(true) == null)
            new GameObject("LocalPointsManager").AddComponent<LocalPointsManager>();
    }

    private static GameObject CreateCanvasRoot(Camera renderCam)
    {
        GameObject obj = new GameObject("MainMenuCanvas", typeof(RectTransform));
        Canvas canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = renderCam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = renderCam;
        canvas.planeDistance = 200f;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        obj.AddComponent<GraphicRaycaster>();
        return obj;
    }

    private static GameObject CreateSafeAreaRoot(Transform parent) { GameObject obj = CreateFullStretchObject("SafeAreaRoot", parent); Type fitterType = FindTypeByName("SafeAreaFitter"); if (fitterType != null && typeof(Component).IsAssignableFrom(fitterType)) obj.AddComponent(fitterType); return obj; }
    private static TMP_Text CreateMetricBox(Transform parent, string name, string labelStr, string valueStr, Color valueColor, float valueSize) { GameObject box = CreateObject(name, parent); Image bg = box.AddComponent<Image>(); bg.sprite = _cardSprite; bg.type = Image.Type.Sliced; bg.color = BgSurface; AddIgnoreLayoutBorder(box.transform, _cardBorderSprite, CardBorder, 1f); VerticalLayoutGroup vlg = box.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(14, 14, 16, 16); vlg.spacing = 8f; vlg.childAlignment = TextAnchor.MiddleCenter; vlg.childControlWidth = true; vlg.childControlHeight = true; CreateText("Label", box.transform, labelStr, 17f, FontStyles.Bold, TextSecondary, TextAlignmentOptions.Center, true); TMP_Text value = CreateText("Value", box.transform, valueStr, valueSize, FontStyles.Bold, valueColor, TextAlignmentOptions.Center, false); value.enableAutoSizing = true; value.fontSizeMin = 18f; value.fontSizeMax = valueSize; return value; }
    private static MainMenuController.NavTab CreatePillNavTab(Transform parent, string name, string labelText, bool active) { GameObject tab = CreateObject(name, parent); tab.AddComponent<LayoutElement>().preferredHeight = 80f; Image hitBg = tab.AddComponent<Image>(); hitBg.color = new Color(1f, 1f, 1f, 0f); HorizontalLayoutGroup hlg = tab.AddComponent<HorizontalLayoutGroup>(); hlg.spacing = 10f; hlg.childAlignment = TextAnchor.MiddleCenter; GameObject dot = CreateObject("IconDot", tab.transform); dot.GetComponent<RectTransform>().sizeDelta = new Vector2(12f, 12f); Image dotImg = dot.AddComponent<Image>(); dotImg.sprite = _circleSprite; dotImg.color = active ? AccentGreen : TextSecondary; TMP_Text label = CreateText("Label", tab.transform, labelText, 25f, active ? FontStyles.Bold : FontStyles.Normal, active ? BadgeTextGreen : TextSecondary, TextAlignmentOptions.Center, false); label.rectTransform.sizeDelta = new Vector2(label.preferredWidth + 10f, 38f); Button btn = tab.AddComponent<Button>(); btn.transition = Selectable.Transition.None; btn.targetGraphic = hitBg; return new MainMenuController.NavTab { button = btn, label = label, iconDot = dotImg }; }

    // BuildLoadingOverlay
    private static (GameObject overlay, CanvasGroup cg, RectTransform pulseIcon, Slider slider, Image fill, TMP_Text status) BuildLoadingOverlay(Transform parent)
    {
        GameObject overlay = CreateFullStretchObject("LoadingOverlay", parent);
        CanvasGroup cg = overlay.AddComponent<CanvasGroup>();
        cg.alpha = 0f;

        Image bg = overlay.AddComponent<Image>();
        bg.color = new Color(BgSurface.r, BgSurface.g, BgSurface.b, 0.97f);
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
        if (_circleSprite != null) dotImg.sprite = _circleSprite;
        dotImg.color = AccentGreen;
        dotImg.raycastTarget = false;

        TMP_Text status = CreateText("LoadingStatusText", center.transform, "Membuka AR & Scan...", 32f, FontStyles.Bold, TextPrimary, TextAlignmentOptions.Center, false);
        status.rectTransform.sizeDelta = new Vector2(640f, 44f);

        GameObject sliderObj = CreateObject("ArLoadingBar", center.transform);
        RectTransform sr = sliderObj.GetComponent<RectTransform>();
        sr.sizeDelta = new Vector2(520f, 14f);

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0f;

        Image trackImg = CreateFullStretchImage("Background", sliderObj.transform, TrackCool);
        if (_pillSprite != null)
        {
            trackImg.sprite = _pillSprite;
            trackImg.type = Image.Type.Sliced;
        }

        GameObject fillArea = CreateFullStretchObject("Fill Area", sliderObj.transform);
        Image fillImg = CreateFullStretchImage("Fill", fillArea.transform, AccentGreen);
        if (_pillSprite != null)
        {
            fillImg.sprite = _pillSprite;
            fillImg.type = Image.Type.Sliced;
        }

        slider.fillRect = fillImg.rectTransform;
        slider.targetGraphic = fillImg;

        overlay.SetActive(false);
        return (overlay, cg, dr, slider, fillImg, status);
    }

    private static void WireController(GameObject canvasObj, GameObject pageHomepage, CanvasGroup homeCg, RectTransform homeRt, GameObject pagePanduan, CanvasGroup panduanCg, RectTransform panduanRt, RectTransform mascotSlotRect, TMP_Text speechBubbleText, MainMenuController.NavTab[] navTabs, RectTransform activeTabPill, Button arButton, TMP_Text headerPointsText, Button startArCta, MainMenuController.FilterChip[] guideFilters, MainMenuController.GuideCardEntry[] guideCards, RectTransform panduanContent, TMP_Text statDate, TMP_Text statToday, TMP_Text statTotal, GameObject loadingOverlay, CanvasGroup loadingCg, RectTransform loadingIcon, Slider loadingSlider, Image loadingFill, TMP_Text loadingStatus)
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
            var el = navProp.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("button").objectReferenceValue = navTabs[i].button;
            el.FindPropertyRelative("label").objectReferenceValue = navTabs[i].label;
            el.FindPropertyRelative("iconDot").objectReferenceValue = navTabs[i].iconDot;
        }

        SerializedProperty filterProp = so.FindProperty("guideFilters");
        filterProp.arraySize = guideFilters.Length;
        for (int i = 0; i < guideFilters.Length; i++)
        {
            var el = filterProp.GetArrayElementAtIndex(i);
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
            var el = guideProp.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("category").stringValue = guideCards[i].category;
            el.FindPropertyRelative("cardObject").objectReferenceValue = guideCards[i].cardObject;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject CreateLayoutCard(string name, Transform parent, Color surfaceColor, Color borderColor, int padding, float spacing) { GameObject card = CreateObject(name, parent); Image bg = card.AddComponent<Image>(); bg.sprite = _cardSprite; bg.type = Image.Type.Sliced; bg.color = surfaceColor; AddIgnoreLayoutBorder(card.transform, _cardBorderSprite, borderColor, 1f); VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(padding + 8, padding + 8, padding, padding); vlg.spacing = spacing; vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; card.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; return card; }
    private static void AddIgnoreLayoutBorder(Transform parent, Sprite borderSprite, Color borderColor, float ppuMult = 1f) { GameObject border = CreateFullStretchObject("Border", parent); border.AddComponent<LayoutElement>().ignoreLayout = true; Image bi = border.AddComponent<Image>(); bi.sprite = borderSprite; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = ppuMult; bi.color = borderColor; bi.raycastTarget = false; }
    private static Button CreatePillButton(string name, Transform parent, string labelText, Color fillColor, Color borderColor, Color textColor, float fontSize, float height) { GameObject btnObj = CreateObject(name, parent); Image bg = btnObj.AddComponent<Image>(); bg.sprite = _pillSprite; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 64f / height; bg.color = fillColor; AddIgnoreLayoutBorder(btnObj.transform, _pillBorderSprite, borderColor, 64f / height); TMP_Text label = CreateText("Label", btnObj.transform, labelText, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, false); StretchFull(label.rectTransform); Button btn = btnObj.AddComponent<Button>(); btn.transition = Selectable.Transition.None; btn.targetGraphic = bg; return btn; }
    private static MainMenuController.FilterChip CreateFilterChip(Transform parent, string category, bool active) { GameObject chip = CreateObject($"Chip_{category}", parent); LayoutElement le = chip.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredHeight = 56f; Image fill = chip.AddComponent<Image>(); fill.sprite = _pillSprite; fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 64f / 56f; fill.color = active ? AccentGreen : CardSurface; GameObject border = CreateFullStretchObject("Border", chip.transform); Image bi = border.AddComponent<Image>(); bi.sprite = _pillBorderSprite; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 64f / 56f; bi.color = active ? AccentGreenDark : CardBorder; bi.raycastTarget = false; TMP_Text label = CreateText("Label", chip.transform, category, 24f, active ? FontStyles.Bold : FontStyles.Normal, active ? PureWhite : TextSecondary, TextAlignmentOptions.Center, false); StretchFull(label.rectTransform, 10f, 0f); Button btn = chip.AddComponent<Button>(); btn.transition = Selectable.Transition.None; btn.targetGraphic = fill; return new MainMenuController.FilterChip { category = category, button = btn, fillImage = fill, borderImage = bi, label = label }; }
    private static RectTransform CreateVerticalScrollView(string name, Transform parent, float topOffset, float bottomOffset, float spacing, int padTop, int padBottom)
    {
        GameObject scrollObj = CreateObject(name, parent);
        RectTransform sr = scrollObj.GetComponent<RectTransform>();
        sr.anchorMin = Vector2.zero;
        sr.anchorMax = Vector2.one;
        sr.offsetMin = new Vector2(SidePadding, bottomOffset);
        sr.offsetMax = new Vector2(-SidePadding, -topOffset);

        ScrollRect scroll = scrollObj.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;

        GameObject viewport = CreateFullStretchObject("Viewport", scrollObj.transform);
        viewport.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        viewport.AddComponent<RectMask2D>();

        GameObject content = CreateObject("Content", viewport.transform);
        RectTransform cr = content.GetComponent<RectTransform>();
        cr.anchorMin = new Vector2(0f, 1f);
        cr.anchorMax = new Vector2(1f, 1f);
        cr.pivot = new Vector2(0.5f, 1f);
        cr.sizeDelta = Vector2.zero;
        cr.anchoredPosition = Vector2.zero;

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(0, 0, padTop, padBottom);
        vlg.spacing = spacing;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;

        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport.GetComponent<RectTransform>();
        scroll.content = cr;
        return cr;
    }
    private static TMP_FontAsset LoadDefaultTmpFont() => TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null ? TMP_Settings.defaultFontAsset : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
    private static GameObject CreateObject(string name, Transform parent) { GameObject o = new GameObject(name, typeof(RectTransform)); o.transform.SetParent(parent, false); return o; }
    private static GameObject CreateFullStretchObject(string name, Transform parent) { GameObject o = CreateObject(name, parent); StretchFull(o.GetComponent<RectTransform>()); return o; }
    private static void StretchFull(RectTransform rt, float px = 0f, float py = 0f) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(px, py); rt.offsetMax = new Vector2(-px, -py); }
    private static Image CreateFullStretchImage(string name, Transform parent, Color color) { GameObject o = CreateFullStretchObject(name, parent); Image i = o.AddComponent<Image>(); i.color = color; i.raycastTarget = false; return i; }
    private static TMP_Text CreateText(string name, Transform parent, string content, float size, FontStyles style, Color color, TextAlignmentOptions align, bool wrap) { GameObject o = CreateObject(name, parent); TextMeshProUGUI t = o.AddComponent<TextMeshProUGUI>(); if (_font != null) t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = style; t.color = color; t.alignment = align; t.enableWordWrapping = wrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; return t; }
    private static Type FindTypeByName(string typeName) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { Type[] types; try { types = a.GetTypes(); } catch { continue; } foreach (Type t in types) if (t.Name == typeName) return t; } return null; }
    private static Color HexColor(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
}