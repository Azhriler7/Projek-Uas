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

public static class MascotRagHudBuilder
{
    private const string ScenePath = "Assets/Scenes/03_MascotRag.unity";
    private const string SpriteFolder = "Assets/Sprites/EcoUI";
    private const string CardSpritePath = SpriteFolder + "/CoolCard.png";
    private const string CardBorderSpritePath = SpriteFolder + "/CoolCardBorder.png";
    private const string PillSpritePath = SpriteFolder + "/CoolPill.png";
    private const string PillBorderSpritePath = SpriteFolder + "/CoolPillBorder.png";

    private const float TopBarHeight = 120f;
    private const float ChatPanelHeight = 132f;
    private const float ChatPanelBottomMargin = 16f;
    private const float FallbackSpawnGap = 24f;

    private static readonly Color TopBarBg = new Color(0.973f, 0.976f, 0.980f, 0.88f);
    private static readonly Color PanelBg = new Color(0.973f, 0.976f, 0.980f, 0.90f);
    private static readonly Color CardBg = new Color(1.000f, 1.000f, 1.000f, 0.94f);
    private static readonly Color BorderCool = new Color(0.835f, 0.863f, 0.886f, 0.95f);
    private static readonly Color TextPrimary = HexColor("#1E2623");
    private static readonly Color TextSecondary = HexColor("#5B6662");
    private static readonly Color BadgeBgGreen = new Color(0.906f, 0.937f, 0.914f, 0.95f);
    private static readonly Color BadgeTextGreen = HexColor("#2F5A36");
    private static readonly Color Syal = HexColor("#528449");
    private static readonly Color BatangTunas = HexColor("#689839");
    private static readonly Color LipatanSyal = HexColor("#45713B");
    private static readonly Color Pipi = HexColor("#FFF2DB");

    private static TMP_FontAsset _font;
    private static Sprite _cardSprite;
    private static Sprite _cardBorderSprite;
    private static Sprite _pillSprite;
    private static Sprite _pillBorderSprite;

    // PatchMascotRagHud
    [MenuItem("Tools/EcoSort/Patch 03_MascotRag HUD")]
    public static void PatchMascotRagHud()
    {
        if (!File.Exists(ScenePath))
        {
            Debug.LogError($"[MascotRagHudBuilder] Scene not found at '{ScenePath}'.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError($"[MascotRagHudBuilder] Failed to open scene '{ScenePath}'.");
            return;
        }

        _font = LoadDefaultTmpFont();
        _cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath);
        _cardBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardBorderSpritePath);
        _pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillSpritePath);
        _pillBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillBorderSpritePath);

        EnsureSingleEventSystem();

        GameObject canvasObj = GameObject.Find("HUD_Canvas");
        if (canvasObj == null)
        {
            Debug.LogError("[MascotRagHudBuilder] 'HUD_Canvas' not found in 03_MascotRag.unity.");
            return;
        }

        ConfigureCanvas(canvasObj);
        RectTransform safeAreaRect = EnsureSafeAreaRoot(canvasObj.transform);

        Transform bottomPanelTr = FindChildRecursive(canvasObj.transform, "BottomChatPanel");
        Transform inputFieldTr = FindChildRecursive(canvasObj.transform, "InputField");
        Transform sendBtnTr = FindChildRecursive(canvasObj.transform, "SendButton");
        Transform spawnBtnTr = FindChildRecursive(canvasObj.transform, "FallbackSpawnButton")
            ?? FindChildRecursive(canvasObj.transform, "SpawnButton");
        Transform bannerTextTr = FindChildRecursive(canvasObj.transform, "BannerText");

        if (bottomPanelTr != null) bottomPanelTr.SetParent(safeAreaRect, false);
        if (spawnBtnTr != null) spawnBtnTr.SetParent(safeAreaRect, false);
        if (bannerTextTr != null) bannerTextTr.SetParent(safeAreaRect, false);

        (RectTransform topBarRect, Button backBtn, TMP_Text statusBadgeText, TMP_Text pointsText) = RebuildTopBar(safeAreaRect);

        PatchBannerText(bannerTextTr);
        PatchFallbackSpawnButton(spawnBtnTr);
        RectTransform chatPanelRect = PatchBottomChatPanel(bottomPanelTr, inputFieldTr, sendBtnTr);

        VerifyAndRepairArReferences(inputFieldTr, bannerTextTr, sendBtnTr);
        WireArHudController(canvasObj, backBtn, statusBadgeText, pointsText);

        Canvas.ForceUpdateCanvases();
        if (topBarRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(topBarRect);
        if (chatPanelRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(chatPanelRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(safeAreaRect);
        Canvas.ForceUpdateCanvases();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[MascotRagHudBuilder] Patched 03_MascotRag HUD successfully.");
    }

    // EventSystemAndCanvas
    private static void EnsureSingleEventSystem()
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

    private static void ConfigureCanvas(GameObject canvasObj)
    {
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        if (canvas == null) canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (canvasObj.GetComponent<GraphicRaycaster>() == null)
        {
            canvasObj.AddComponent<GraphicRaycaster>();
        }
    }

    private static RectTransform EnsureSafeAreaRoot(Transform canvasTransform)
    {
        Transform existing = canvasTransform.Find("SafeAreaRoot");
        GameObject safeAreaObj = existing != null
            ? existing.gameObject
            : new GameObject("SafeAreaRoot", typeof(RectTransform));

        if (existing == null) safeAreaObj.transform.SetParent(canvasTransform, false);

        RectTransform rt = safeAreaObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localPosition = Vector3.zero;
        rt.localScale = Vector3.one;

        Type fitterType = FindTypeByName("SafeAreaFitter");
        if (fitterType != null && typeof(Component).IsAssignableFrom(fitterType) && safeAreaObj.GetComponent(fitterType) == null)
        {
            safeAreaObj.AddComponent(fitterType);
        }

        return rt;
    }

    // RebuildTopBar
    private static (RectTransform rect, Button backBtn, TMP_Text statusBadgeText, TMP_Text pointsText) RebuildTopBar(RectTransform safeAreaRect)
    {
        Transform oldTop = safeAreaRect.Find("TopBar");
        if (oldTop != null) UnityEngine.Object.DestroyImmediate(oldTop.gameObject);

        GameObject topBar = new GameObject("TopBar", typeof(RectTransform));
        topBar.transform.SetParent(safeAreaRect, false);

        RectTransform rt = topBar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, TopBarHeight);

        Image bg = topBar.AddComponent<Image>();
        bg.color = TopBarBg;
        bg.raycastTarget = false;

        HorizontalLayoutGroup hlg = topBar.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(28, 28, 20, 20);
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject divider = new GameObject("BottomDivider", typeof(RectTransform));
        divider.transform.SetParent(topBar.transform, false);
        divider.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform dr = divider.GetComponent<RectTransform>();
        dr.anchorMin = Vector2.zero;
        dr.anchorMax = new Vector2(1f, 0f);
        dr.pivot = new Vector2(0.5f, 0f);
        dr.sizeDelta = new Vector2(0f, 2f);
        Image di = divider.AddComponent<Image>();
        di.color = BorderCool;
        di.raycastTarget = false;

        Button backBtn = CreateStyledPillButton("BackButton", topBar.transform, "Kembali", CardBg, BorderCool, TextPrimary, 24f, 66f);
        LayoutElement backLe = backBtn.gameObject.AddComponent<LayoutElement>();
        backLe.preferredWidth = 176f;
        backLe.minWidth = 156f;
        backLe.preferredHeight = 66f;

        GameObject badgeSlot = new GameObject("RagStatusSlot", typeof(RectTransform));
        badgeSlot.transform.SetParent(topBar.transform, false);
        LayoutElement slotLe = badgeSlot.AddComponent<LayoutElement>();
        slotLe.flexibleWidth = 1f;
        slotLe.preferredHeight = 56f;

        GameObject statusBadge = new GameObject("RagStatusBadge", typeof(RectTransform));
        statusBadge.transform.SetParent(badgeSlot.transform, false);
        RectTransform sbRect = statusBadge.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.5f, 0.5f);
        sbRect.anchorMax = new Vector2(0.5f, 0.5f);
        sbRect.sizeDelta = new Vector2(220f, 52f);
        Image sbImg = statusBadge.AddComponent<Image>();
        ApplySlicedSprite(sbImg, _pillSprite, 64f / 52f, new Color(Syal.r, Syal.g, Syal.b, 0.92f));
        sbImg.raycastTarget = false;

        TMP_Text sbLabel = CreateTmpText("Label", statusBadge.transform, "RAG Siap", 22f, FontStyles.Bold, Pipi, TextAlignmentOptions.Center, false);
        StretchFull(sbLabel.rectTransform, 14f, 0f);

        GameObject pointsPill = new GameObject("PointsPill", typeof(RectTransform));
        pointsPill.transform.SetParent(topBar.transform, false);
        LayoutElement pLe = pointsPill.AddComponent<LayoutElement>();
        pLe.preferredWidth = 176f;
        pLe.minWidth = 150f;
        pLe.preferredHeight = 56f;
        Image pImg = pointsPill.AddComponent<Image>();
        ApplySlicedSprite(pImg, _pillSprite, 64f / 56f, BadgeBgGreen);
        pImg.raycastTarget = false;

        TMP_Text pointsText = CreateTmpText("Label", pointsPill.transform, "0 Poin", 23f, FontStyles.Bold, BadgeTextGreen, TextAlignmentOptions.Center, false);
        StretchFull(pointsText.rectTransform, 12f, 0f);

        return (rt, backBtn, sbLabel, pointsText);
    }

    // PatchBannerAndSpawn
    private static void PatchBannerText(Transform bannerTr)
    {
        if (bannerTr == null) return;

        RectTransform rt = bannerTr.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -(TopBarHeight + 14f));
        rt.sizeDelta = new Vector2(-64f, 54f);

        TMP_Text tmp = bannerTr.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            if (_font != null) tmp.font = _font;
            tmp.fontSize = 24f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Pipi;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = true;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(30, 38, 35, 220);
            tmp.raycastTarget = false;
        }
    }

    private static void PatchFallbackSpawnButton(Transform spawnTr)
    {
        if (spawnTr == null) return;

        spawnTr.name = "FallbackSpawnButton";
        RectTransform rt = spawnTr.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-24f, ChatPanelBottomMargin + ChatPanelHeight + FallbackSpawnGap);
        rt.sizeDelta = new Vector2(246f, 72f);
        rt.localScale = Vector3.one;

        LayoutElement existingLe = spawnTr.GetComponent<LayoutElement>();
        if (existingLe != null) UnityEngine.Object.DestroyImmediate(existingLe);

        Image bg = spawnTr.GetComponent<Image>();
        if (bg != null)
        {
            ApplySlicedSprite(bg, _pillSprite, 64f / 72f, CardBg);
            bg.raycastTarget = true;
        }

        RemoveOldChildBorder(spawnTr);
        AddIgnoreLayoutBorder(spawnTr, _pillBorderSprite, Syal, 64f / 72f);

        TMP_Text label = spawnTr.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            if (_font != null) label.font = _font;
            label.text = "Spawn Maskot";
            label.fontSize = 23f;
            label.fontStyle = FontStyles.Bold;
            label.color = BadgeTextGreen;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            StretchFull(label.rectTransform, 14f, 0f);
        }
    }

    // PatchBottomChatPanel
    private static RectTransform PatchBottomChatPanel(Transform panelTr, Transform inputTr, Transform sendTr)
    {
        if (panelTr == null) return null;

        RectTransform pr = panelTr.GetComponent<RectTransform>();
        pr.anchorMin = new Vector2(0f, 0f);
        pr.anchorMax = new Vector2(1f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, ChatPanelBottomMargin);
        pr.sizeDelta = new Vector2(-48f, ChatPanelHeight);
        pr.localScale = Vector3.one;

        Image panelBg = panelTr.GetComponent<Image>();
        if (panelBg != null)
        {
            ApplySlicedSprite(panelBg, _cardSprite, 1f, PanelBg);
            panelBg.raycastTarget = true;
        }

        HorizontalLayoutGroup hlg = panelTr.GetComponent<HorizontalLayoutGroup>();
        if (hlg == null) hlg = panelTr.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(20, 20, 20, 20);
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        RemoveOldChildBorder(panelTr);
        AddIgnoreLayoutBorder(panelTr, _cardBorderSprite, BorderCool, 1f);

        if (inputTr != null)
        {
            inputTr.SetParent(panelTr, false);
            inputTr.SetAsLastSibling();
            PatchInputField(inputTr);
        }

        if (sendTr != null)
        {
            sendTr.SetParent(panelTr, false);
            sendTr.SetAsLastSibling();
            PatchSendButton(sendTr);
        }

        return pr;
    }

    private static void PatchInputField(Transform inputTr)
    {
        RectTransform rt = inputTr.GetComponent<RectTransform>();
        rt.localScale = Vector3.one;

        LayoutElement le = inputTr.GetComponent<LayoutElement>();
        if (le == null) le = inputTr.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        le.preferredWidth = 0f;
        le.preferredHeight = 84f;
        le.minHeight = 84f;

        Image bg = inputTr.GetComponent<Image>();
        if (bg != null)
        {
            ApplySlicedSprite(bg, _cardSprite, 1.35f, new Color(1f, 1f, 1f, 0.97f));
            bg.raycastTarget = true;
        }

        RemoveOldChildBorder(inputTr);
        AddIgnoreLayoutBorder(inputTr, _cardBorderSprite, BorderCool, 1.35f);

        Transform textArea = inputTr.Find("Text Area");
        if (textArea != null)
        {
            RectTransform taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(22f, 12f);
            taRt.offsetMax = new Vector2(-22f, -12f);
        }

        TMP_InputField field = inputTr.GetComponent<TMP_InputField>();
        if (field != null)
        {
            field.pointSize = 26f;
            if (field.textComponent != null)
            {
                if (_font != null) field.textComponent.font = _font;
                field.textComponent.fontSize = 26f;
                field.textComponent.color = TextPrimary;
                field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (field.placeholder is TMP_Text ph)
            {
                if (_font != null) ph.font = _font;
                ph.text = "Tanya soal pilah sampah...";
                ph.fontSize = 24f;
                ph.color = TextSecondary;
                ph.alignment = TextAlignmentOptions.MidlineLeft;
                ph.enableWordWrapping = false;
            }
        }
    }

    private static void PatchSendButton(Transform sendTr)
    {
        RectTransform rt = sendTr.GetComponent<RectTransform>();
        rt.localScale = Vector3.one;

        LayoutElement le = sendTr.GetComponent<LayoutElement>();
        if (le == null) le = sendTr.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 176f;
        le.minWidth = 176f;
        le.flexibleWidth = 0f;
        le.preferredHeight = 84f;
        le.minHeight = 84f;

        Image bg = sendTr.GetComponent<Image>();
        if (bg != null)
        {
            ApplySlicedSprite(bg, _pillSprite, 64f / 84f, BatangTunas);
            bg.raycastTarget = true;
        }

        RemoveOldChildBorder(sendTr);
        AddIgnoreLayoutBorder(sendTr, _pillBorderSprite, LipatanSyal, 64f / 84f);

        TMP_Text label = sendTr.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            if (_font != null) label.font = _font;
            label.text = "Kirim";
            label.fontSize = 27f;
            label.fontStyle = FontStyles.Bold;
            label.color = Pipi;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            StretchFull(label.rectTransform, 10f, 0f);
        }
    }

    // VerifyAndWireReferences
    private static void VerifyAndRepairArReferences(Transform inputFieldTr, Transform bannerTextTr, Transform sendBtnTr)
    {
        GeminiRagChatController rag = UnityEngine.Object.FindObjectOfType<GeminiRagChatController>(true);
        VuforiaMascotAnchor anchor = UnityEngine.Object.FindObjectOfType<VuforiaMascotAnchor>(true);
        CameraFallbackSpawner fallback = UnityEngine.Object.FindObjectOfType<CameraFallbackSpawner>(true);

        if (rag != null)
        {
            SerializedObject so = new SerializedObject(rag);
            bool changed = false;

            SerializedProperty modelProp = so.FindProperty("modelName");
            if (modelProp != null && (string.IsNullOrEmpty(modelProp.stringValue) || modelProp.stringValue == "gemini-2.5-flash"))
            {
                modelProp.stringValue = "gemini-3.5-flash-lite";
                changed = true;
            }

            if (so.FindProperty("mascotAnchor") != null && so.FindProperty("mascotAnchor").objectReferenceValue == null && anchor != null)
            {
                so.FindProperty("mascotAnchor").objectReferenceValue = anchor;
                changed = true;
            }
            if (so.FindProperty("fallbackSpawner") != null && so.FindProperty("fallbackSpawner").objectReferenceValue == null && fallback != null)
            {
                so.FindProperty("fallbackSpawner").objectReferenceValue = fallback;
                changed = true;
            }
            if (so.FindProperty("inputField") != null && so.FindProperty("inputField").objectReferenceValue == null && inputFieldTr != null)
            {
                so.FindProperty("inputField").objectReferenceValue = inputFieldTr.GetComponent<TMP_InputField>();
                changed = true;
            }
            if (so.FindProperty("sendButton") != null && so.FindProperty("sendButton").objectReferenceValue == null && sendBtnTr != null)
            {
                so.FindProperty("sendButton").objectReferenceValue = sendBtnTr.GetComponent<Button>();
                changed = true;
            }
            if (so.FindProperty("bannerText") != null && so.FindProperty("bannerText").objectReferenceValue == null && bannerTextTr != null)
            {
                so.FindProperty("bannerText").objectReferenceValue = bannerTextTr.GetComponent<TMP_Text>();
                changed = true;
            }

            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }

        if (fallback != null)
        {
            SerializedObject fso = new SerializedObject(fallback);
            if (fso.FindProperty("arCamera") != null && fso.FindProperty("arCamera").objectReferenceValue == null && Camera.main != null)
            {
                fso.FindProperty("arCamera").objectReferenceValue = Camera.main;
                fso.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void WireArHudController(GameObject canvasObj, Button backBtn, TMP_Text statusBadgeText, TMP_Text pointsText)
    {
        ArHudController hud = canvasObj.GetComponent<ArHudController>();
        if (hud == null) hud = canvasObj.AddComponent<ArHudController>();

        SerializedObject so = new SerializedObject(hud);
        so.FindProperty("backButton").objectReferenceValue = backBtn;
        so.FindProperty("statusBadgeText").objectReferenceValue = statusBadgeText;
        so.FindProperty("pointsText").objectReferenceValue = pointsText;
        so.FindProperty("mainMenuSceneName").stringValue = "02_MainMenu";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Helpers
    private static Button CreateStyledPillButton(string name, Transform parent, string labelText, Color fillColor, Color borderColor, Color textColor, float fontSize, float height)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        Image bg = obj.AddComponent<Image>();
        ApplySlicedSprite(bg, _pillSprite, 64f / height, fillColor);
        bg.raycastTarget = true;

        AddIgnoreLayoutBorder(obj.transform, _pillBorderSprite, borderColor, 64f / height);

        TMP_Text label = CreateTmpText("Label", obj.transform, labelText, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, false);
        StretchFull(label.rectTransform, 14f, 0f);

        Button btn = obj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = bg;
        return btn;
    }

    private static void AddIgnoreLayoutBorder(Transform parent, Sprite borderSprite, Color borderColor, float ppuMult)
    {
        if (borderSprite == null) return;

        GameObject border = new GameObject("Border", typeof(RectTransform));
        border.transform.SetParent(parent, false);
        border.AddComponent<LayoutElement>().ignoreLayout = true;
        StretchFull(border.GetComponent<RectTransform>());

        Image bi = border.AddComponent<Image>();
        bi.sprite = borderSprite;
        bi.type = Image.Type.Sliced;
        bi.pixelsPerUnitMultiplier = ppuMult;
        bi.color = borderColor;
        bi.raycastTarget = false;
    }

    private static void RemoveOldChildBorder(Transform parent)
    {
        Transform old = parent.Find("Border");
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
    }

    private static void ApplySlicedSprite(Image img, Sprite sprite, float ppuMult, Color color)
    {
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMult;
        }
        img.color = color;
    }

    private static TMP_Text CreateTmpText(string name, Transform parent, string content, float fontSize, FontStyles style, Color color, TextAlignmentOptions alignment, bool wrap)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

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

    private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        foreach (Transform child in root)
        {
            if (child.name == targetName) return child;
            Transform found = FindChildRecursive(child, targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static TMP_FontAsset LoadDefaultTmpFont()
    {
        if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
        {
            return TMP_Settings.defaultFontAsset;
        }
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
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