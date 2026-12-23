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

public static class SplashScreenBuilder
{
    private const string ScenePath = "Assets/Scenes/01_SplashScreen.unity";
    private const string GeneratedSpriteFolder = "Assets/Sprites/SplashUI";
    private const string CircleSpritePath = GeneratedSpriteFolder + "/SplashCircle.png";
    private const string CardSpritePath = GeneratedSpriteFolder + "/SplashRoundedCard.png";
    private const string PillSpritePath = GeneratedSpriteFolder + "/SplashPill.png";

    // Mascot color palette constants
    private static readonly Color DaunMuda = HexColor("#7BAA48");
    private static readonly Color BatangTunas = HexColor("#689839");
    private static readonly Color Syal = HexColor("#528449");
    private static readonly Color LipatanSyal = HexColor("#45713B");
    private static readonly Color Ransel = HexColor("#51854D");
    private static readonly Color TaliRansel = HexColor("#497A48");
    private static readonly Color BuluUtama = HexColor("#9F958B");
    private static readonly Color BelangEkor = HexColor("#594E46");
    private static readonly Color TopengMata = HexColor("#544B45");
    private static readonly Color Pipi = HexColor("#FFF2DB");
    private static readonly Color Moncong = HexColor("#F5E6CE");
    private static readonly Color TelingaDalam = HexColor("#675550");

    // Warm bone-white UI theme
    private static readonly Color BgWarmWhite = HexColor("#F7F4EA");
    private static readonly Color CardSurface = HexColor("#FFFDF7");
    private static readonly Color BorderWarm = HexColor("#D8D2C2");
    private static readonly Color TrackWarm = HexColor("#E4DFD0");
    private static readonly Color TextPrimary = HexColor("#2D4A2B");
    private static readonly Color TextSecondary = HexColor("#594E46");
    private static readonly Color ShadowWarm = new Color(0.176f, 0.290f, 0.169f, 0.08f);

    [MenuItem("Tools/EcoSort/Build 01_SplashScreen")]
    public static void BuildSplashScreen()
    {
        if (!File.Exists(ScenePath))
        {
            Debug.LogError($"[SplashScreenBuilder] Scene not found at '{ScenePath}'.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError($"[SplashScreenBuilder] Failed to open scene '{ScenePath}'.");
            return;
        }

        TMP_FontAsset defaultFont = LoadDefaultTmpFont();
        Sprite circleSprite = EnsureCircleSprite(CircleSpritePath, 128);
        Sprite cardSprite = EnsureRoundedRectSprite(CardSpritePath, 160, 160, 36);
        Sprite pillSprite = EnsurePillSprite(PillSpritePath, 128, 64);

        ConfigureMainCamera();
        EnsureEventSystem();

        GameObject existingCanvas = GameObject.Find("SplashCanvas");
        if (existingCanvas != null)
        {
            UnityEngine.Object.DestroyImmediate(existingCanvas);
        }

        GameObject canvasObj = CreateCanvasRoot();
        CreateFullStretchImage("Background", canvasObj.transform, BgWarmWhite, null);

        GameObject safeAreaObj = CreateSafeAreaRoot(canvasObj.transform);
        GameObject contentRoot = CreateFullStretchObject("ContentRoot", safeAreaObj.transform);
        CanvasGroup canvasGroup = contentRoot.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;

        BuildCenterGroup(contentRoot.transform, defaultFont, circleSprite, cardSprite, pillSprite);
        (Slider loadingBar, TMP_Text statusText) = BuildBottomGroup(contentRoot.transform, defaultFont, pillSprite);

        WireController(canvasObj, canvasGroup, loadingBar, statusText);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[SplashScreenBuilder] Built and saved 01_SplashScreen (warm off-white theme).");
    }

    // Camera clear color matches warm background
    private static void ConfigureMainCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            cam = UnityEngine.Object.FindObjectOfType<Camera>();
        }

        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgWarmWhite;
        }
    }

    // Single EventSystem with InputSystemUIInputModule
    private static void EnsureEventSystem()
    {
        EventSystem[] existingSystems = UnityEngine.Object.FindObjectsOfType<EventSystem>(true);
        EventSystem primary;

        if (existingSystems.Length > 0)
        {
            primary = existingSystems[0];
            for (int i = 1; i < existingSystems.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(existingSystems[i].gameObject);
            }
        }
        else
        {
            GameObject esObj = new GameObject("EventSystem");
            primary = esObj.AddComponent<EventSystem>();
        }

        StandaloneInputModule legacyModule = primary.GetComponent<StandaloneInputModule>();
        if (legacyModule != null)
        {
            UnityEngine.Object.DestroyImmediate(legacyModule);
        }

        if (primary.GetComponent<InputSystemUIInputModule>() == null)
        {
            primary.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    // Canvas setup (1080x1920, Match 0.5)
    private static GameObject CreateCanvasRoot()
    {
        GameObject canvasObj = new GameObject("SplashCanvas", typeof(RectTransform));
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        return canvasObj;
    }

    private static GameObject CreateSafeAreaRoot(Transform parent)
    {
        GameObject safeAreaObj = CreateFullStretchObject("SafeAreaRoot", parent);
        Type safeAreaType = FindTypeByName("SafeAreaFitter");
        if (safeAreaType != null && typeof(Component).IsAssignableFrom(safeAreaType))
        {
            safeAreaObj.AddComponent(safeAreaType);
        }
        else
        {
            Debug.Log("[SplashScreenBuilder] SafeAreaFitter not found in project; skipped attaching.");
        }

        return safeAreaObj;
    }

    // Center layout: brand title, tagline, proportional mascot card, category pills
    private static void BuildCenterGroup(
        Transform parent,
        TMP_FontAsset font,
        Sprite circleSprite,
        Sprite cardSprite,
        Sprite pillSprite)
    {
        GameObject centerObj = new GameObject("CenterGroup", typeof(RectTransform));
        centerObj.transform.SetParent(parent, false);

        RectTransform centerRect = centerObj.GetComponent<RectTransform>();
        centerRect.anchorMin = new Vector2(0.5f, 0.5f);
        centerRect.anchorMax = new Vector2(0.5f, 0.5f);
        centerRect.pivot = new Vector2(0.5f, 0.5f);
        centerRect.anchoredPosition = new Vector2(0f, 80f);
        centerRect.sizeDelta = new Vector2(920f, 1080f);

        VerticalLayoutGroup vlg = centerObj.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 24f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        // Top sprout accent badge
        GameObject topBadge = new GameObject("BrandAccent", typeof(RectTransform));
        topBadge.transform.SetParent(centerObj.transform, false);
        LayoutElement badgeLe = topBadge.AddComponent<LayoutElement>();
        badgeLe.preferredWidth = 176f;
        badgeLe.preferredHeight = 40f;
        Image badgeImg = topBadge.AddComponent<Image>();
        badgeImg.sprite = pillSprite;
        badgeImg.type = Image.Type.Sliced;
        badgeImg.pixelsPerUnitMultiplier = 64f / 40f;
        badgeImg.color = Moncong;
        badgeImg.raycastTarget = false;

        TMP_Text badgeLabel = CreateText(
            "Label",
            topBadge.transform,
            "ECO CAMPUS",
            font,
            20f,
            FontStyles.Bold,
            Syal,
            TextAlignmentOptions.Center,
            40f);
        badgeLabel.characterSpacing = 6f;
        badgeLabel.enableWordWrapping = false;
        StretchFull(badgeLabel.rectTransform);

        TMP_Text title = CreateText(
            "AppTitle",
            centerObj.transform,
            "PILAHIN",
            font,
            82f,
            FontStyles.Bold,
            TextPrimary,
            TextAlignmentOptions.Center,
            96f);
        title.characterSpacing = 8f;
        title.enableWordWrapping = false;

        TMP_Text tagline = CreateText(
            "TaglineText",
            centerObj.transform,
            "Yuk, Pilah Sampahmu!",
            font,
            34f,
            FontStyles.Normal,
            TextSecondary,
            TextAlignmentOptions.Center,
            46f);
        tagline.enableWordWrapping = false;

        CreateSpacer("Spacer_Frame", centerObj.transform, 16f);

        BuildMascotFrame(centerObj.transform, font, circleSprite, cardSprite);

        CreateSpacer("Spacer_Pills", centerObj.transform, 18f);

        BuildCategoryPills(centerObj.transform, font, pillSprite);
    }

    // Proportional mascot illustration card with warm border and soft shadow
    private static void BuildMascotFrame(
        Transform parent,
        TMP_FontAsset font,
        Sprite circleSprite,
        Sprite cardSprite)
    {
        const float frameW = 540f;
        const float frameH = 540f;

        GameObject slotObj = new GameObject("MascotFrame", typeof(RectTransform));
        slotObj.transform.SetParent(parent, false);
        RectTransform slotRect = slotObj.GetComponent<RectTransform>();
        slotRect.sizeDelta = new Vector2(frameW, frameH);

        LayoutElement le = slotObj.AddComponent<LayoutElement>();
        le.preferredWidth = frameW;
        le.preferredHeight = frameH;
        le.minWidth = frameW;
        le.minHeight = frameH;

        // Soft shadow behind card
        GameObject shadowObj = CreateFullStretchObject("Shadow", slotObj.transform);
        RectTransform shadowRect = shadowObj.GetComponent<RectTransform>();
        shadowRect.offsetMin = new Vector2(8f, -14f);
        shadowRect.offsetMax = new Vector2(-8f, -14f);
        Image shadowImg = shadowObj.AddComponent<Image>();
        shadowImg.sprite = cardSprite;
        shadowImg.type = Image.Type.Sliced;
        shadowImg.pixelsPerUnitMultiplier = 0.72f;
        shadowImg.color = ShadowWarm;
        shadowImg.raycastTarget = false;

        // Outer hairline border
        GameObject borderObj = CreateFullStretchObject("CardBorder", slotObj.transform);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = cardSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.pixelsPerUnitMultiplier = 0.72f;
        borderImg.color = BorderWarm;
        borderImg.raycastTarget = false;

        // Inner surface
        GameObject surfaceObj = CreateFullStretchObject("CardSurface", borderObj.transform);
        RectTransform surfaceRect = surfaceObj.GetComponent<RectTransform>();
        surfaceRect.offsetMin = new Vector2(3f, 3f);
        surfaceRect.offsetMax = new Vector2(-3f, -3f);
        Image surfaceImg = surfaceObj.AddComponent<Image>();
        surfaceImg.sprite = cardSprite;
        surfaceImg.type = Image.Type.Sliced;
        surfaceImg.pixelsPerUnitMultiplier = 0.75f;
        surfaceImg.color = CardSurface;
        surfaceImg.raycastTarget = false;

        // Warm cream backdrop circle inside card
        GameObject backdropObj = new GameObject("MascotBackdrop", typeof(RectTransform));
        backdropObj.transform.SetParent(surfaceObj.transform, false);
        RectTransform backdropRect = backdropObj.GetComponent<RectTransform>();
        backdropRect.anchorMin = new Vector2(0.5f, 0.5f);
        backdropRect.anchorMax = new Vector2(0.5f, 0.5f);
        backdropRect.pivot = new Vector2(0.5f, 0.5f);
        backdropRect.sizeDelta = new Vector2(400f, 400f);
        Image backdropImg = backdropObj.AddComponent<Image>();
        backdropImg.sprite = circleSprite;
        backdropImg.color = Pipi;
        backdropImg.raycastTarget = false;

        // Accent leaf dots for subtle Tunas flair
        CreateDot("AccentDot_TopRight", surfaceObj.transform, circleSprite, DaunMuda, new Vector2(182f, 182f), 28f);
        CreateDot("AccentDot_BottomLeft", surfaceObj.transform, circleSprite, Syal, new Vector2(-188f, -172f), 18f);

        Sprite mascotSprite = FindMascotSprite();

        GameObject mascotObj = new GameObject("MascotImage", typeof(RectTransform));
        mascotObj.transform.SetParent(surfaceObj.transform, false);
        RectTransform mascotRect = mascotObj.GetComponent<RectTransform>();
        mascotRect.anchorMin = new Vector2(0.5f, 0.5f);
        mascotRect.anchorMax = new Vector2(0.5f, 0.5f);
        mascotRect.pivot = new Vector2(0.5f, 0.5f);
        mascotRect.sizeDelta = new Vector2(450f, 450f);

        Image mascotImg = mascotObj.AddComponent<Image>();
        mascotImg.preserveAspect = true;
        mascotImg.raycastTarget = false;

        if (mascotSprite != null)
        {
            mascotImg.sprite = mascotSprite;
            mascotImg.color = Color.white;
            Debug.Log($"[SplashScreenBuilder] Auto-assigned mascot sprite: {AssetDatabase.GetAssetPath(mascotSprite)}");
        }
        else
        {
            mascotImg.enabled = false;

            TMP_Text placeholder = CreateText(
                "MascotPlaceholderLabel",
                surfaceObj.transform,
                "ILUSTRASI MASKOT",
                font,
                26f,
                FontStyles.Bold,
                BuluUtama,
                TextAlignmentOptions.Center,
                40f);
            placeholder.characterSpacing = 4f;
            placeholder.enableWordWrapping = false;
            StretchFull(placeholder.rectTransform);
        }
    }

    private static void BuildCategoryPills(Transform parent, TMP_FontAsset font, Sprite pillSprite)
    {
        GameObject rowObj = new GameObject("CategoryPills", typeof(RectTransform));
        rowObj.transform.SetParent(parent, false);

        LayoutElement rowLe = rowObj.AddComponent<LayoutElement>();
        rowLe.preferredHeight = 58f;
        rowLe.minHeight = 58f;

        HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 18f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        CreateCategoryPill("Pill_Organik", rowObj.transform, "Organik", 184f, BatangTunas, LipatanSyal, font, pillSprite);
        CreateCategoryPill("Pill_Anorganik", rowObj.transform, "Anorganik", 214f, Ransel, TaliRansel, font, pillSprite);
        CreateCategoryPill("Pill_B3", rowObj.transform, "B3", 120f, BelangEkor, TopengMata, font, pillSprite);
    }

    private static void CreateCategoryPill(
        string name,
        Transform parent,
        string label,
        float width,
        Color fillColor,
        Color borderColor,
        TMP_FontAsset font,
        Sprite pillSprite)
    {
        GameObject pillObj = new GameObject(name, typeof(RectTransform));
        pillObj.transform.SetParent(parent, false);
        RectTransform pillRect = pillObj.GetComponent<RectTransform>();
        pillRect.sizeDelta = new Vector2(width, 54f);

        Image borderImg = pillObj.AddComponent<Image>();
        borderImg.sprite = pillSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.pixelsPerUnitMultiplier = 64f / 54f;
        borderImg.color = borderColor;
        borderImg.raycastTarget = false;

        GameObject innerObj = CreateFullStretchObject("Fill", pillObj.transform);
        RectTransform innerRect = innerObj.GetComponent<RectTransform>();
        innerRect.offsetMin = new Vector2(2f, 2f);
        innerRect.offsetMax = new Vector2(-2f, -2f);

        Image fillImg = innerObj.AddComponent<Image>();
        fillImg.sprite = pillSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.pixelsPerUnitMultiplier = 64f / 50f;
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        TMP_Text text = CreateText(
            "Label",
            pillObj.transform,
            label,
            font,
            24f,
            FontStyles.Bold,
            Pipi,
            TextAlignmentOptions.Center,
            54f);
        text.enableWordWrapping = false;
        StretchFull(text.rectTransform, 12f, 0f);
    }

    // Bottom thin loading bar and status text
    private static (Slider loadingBar, TMP_Text statusText) BuildBottomGroup(
        Transform parent,
        TMP_FontAsset font,
        Sprite pillSprite)
    {
        GameObject bottomObj = new GameObject("BottomGroup", typeof(RectTransform));
        bottomObj.transform.SetParent(parent, false);

        RectTransform bottomRect = bottomObj.GetComponent<RectTransform>();
        bottomRect.anchorMin = new Vector2(0.5f, 0f);
        bottomRect.anchorMax = new Vector2(0.5f, 0f);
        bottomRect.pivot = new Vector2(0.5f, 0f);
        bottomRect.anchoredPosition = new Vector2(0f, 148f);
        bottomRect.sizeDelta = new Vector2(680f, 96f);

        VerticalLayoutGroup vlg = bottomObj.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 18f;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        GameObject sliderObj = new GameObject("LoadingBar", typeof(RectTransform));
        sliderObj.transform.SetParent(bottomObj.transform, false);
        RectTransform sliderRect = sliderObj.GetComponent<RectTransform>();
        sliderRect.sizeDelta = new Vector2(620f, 14f);

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0f;

        GameObject trackObj = CreateFullStretchObject("Background", sliderObj.transform);
        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = pillSprite;
        trackImg.type = Image.Type.Sliced;
        trackImg.pixelsPerUnitMultiplier = 64f / 14f;
        trackImg.color = TrackWarm;
        trackImg.raycastTarget = false;

        GameObject fillAreaObj = CreateFullStretchObject("Fill Area", sliderObj.transform);
        GameObject fillObj = CreateFullStretchObject("Fill", fillAreaObj.transform);
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.sprite = pillSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.pixelsPerUnitMultiplier = 64f / 14f;
        fillImg.color = DaunMuda;
        fillImg.raycastTarget = false;

        slider.fillRect = fillImg.rectTransform;
        slider.targetGraphic = fillImg;

        TMP_Text statusText = CreateText(
            "StatusText",
            bottomObj.transform,
            "Menyiapkan ruang pilah...",
            font,
            24f,
            FontStyles.Normal,
            TextSecondary,
            TextAlignmentOptions.Center,
            36f);
        statusText.enableWordWrapping = false;
        statusText.rectTransform.sizeDelta = new Vector2(620f, 36f);

        return (slider, statusText);
    }

    private static void WireController(
        GameObject canvasObj,
        CanvasGroup canvasGroup,
        Slider loadingBar,
        TMP_Text statusText)
    {
        SplashScreenController controller = canvasObj.AddComponent<SplashScreenController>();
        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("contentCanvasGroup").objectReferenceValue = canvasGroup;
        so.FindProperty("loadingBar").objectReferenceValue = loadingBar;
        so.FindProperty("statusText").objectReferenceValue = statusText;
        so.FindProperty("nextSceneName").stringValue = "02_MainMenu";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Asset and sprite helpers
    private static TMP_FontAsset LoadDefaultTmpFont()
    {
        if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
        {
            return TMP_Settings.defaultFontAsset;
        }

        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
    }

    private static Sprite FindMascotSprite()
    {
        string[] keywords = { "mascot", "maskot", "raccoon", "rakun", "pilahin", "ecosort" };
        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets" });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(GeneratedSpriteFolder, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/Sprites/EcoUI", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/TextMesh Pro", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/TutorialInfo", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            foreach (string keyword in keywords)
            {
                if (lower.Contains(keyword))
                {
                    return AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }
            }
        }

        return null;
    }

    private static Sprite EnsureCircleSprite(string path, int size)
    {
        EnsureFolder(GeneratedSpriteFolder);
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
                    float alpha = Mathf.Clamp01(r - dist + 0.5f);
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

    private static Sprite EnsureRoundedRectSprite(string path, int width, int height, int radius)
    {
        EnsureFolder(GeneratedSpriteFolder);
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
                    float alpha = Mathf.Clamp01(r - dist + 0.5f);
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

    private static Sprite EnsurePillSprite(string path, int width, int height)
    {
        EnsureFolder(GeneratedSpriteFolder);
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
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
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

    private static Sprite ConfigureSpriteImporter(string path, Vector4 border)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void EnsureFolder(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath))
        {
            return;
        }

        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    // UI helpers
    private static void CreateDot(string name, Transform parent, Sprite circleSprite, Color color, Vector2 pos, float size)
    {
        GameObject dotObj = new GameObject(name, typeof(RectTransform));
        dotObj.transform.SetParent(parent, false);
        RectTransform rt = dotObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);
        Image img = dotObj.AddComponent<Image>();
        img.sprite = circleSprite;
        img.color = color;
        img.raycastTarget = false;
    }

    private static GameObject CreateFullStretchObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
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

    private static Image CreateFullStretchImage(string name, Transform parent, Color color, Sprite sprite)
    {
        GameObject obj = CreateFullStretchObject(name, parent);
        Image img = obj.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        string content,
        TMP_FontAsset font,
        float fontSize,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment,
        float height)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        obj.GetComponent<RectTransform>().sizeDelta = new Vector2(880f, height);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            tmp.font = font;
        }
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void CreateSpacer(string name, Transform parent, float height)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        obj.GetComponent<RectTransform>().sizeDelta = new Vector2(10f, height);
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
    }

    private static Type FindTypeByName(string typeName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch
            {
                continue;
            }

            foreach (Type t in types)
            {
                if (t.Name == typeName)
                {
                    return t;
                }
            }
        }

        return null;
    }

    private static Color HexColor(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
    }
}
