using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class MascotRagSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/03_MascotRag.unity";
    private const string BackupFolder = "Assets/Scenes/Backups";
    private const string SpriteFolder = "Assets/Sprites/EcoUI";
    private const string PrefabPath = "Assets/Prefabs/MascotPlaceholder.prefab";

    private const string CardSpritePath = SpriteFolder + "/CoolCard.png";
    private const string CardBorderSpritePath = SpriteFolder + "/CoolCardBorder.png";
    private const string PillSpritePath = SpriteFolder + "/CoolPill.png";
    private const string PillBorderSpritePath = SpriteFolder + "/CoolPillBorder.png";
    private const string CircleSpritePath = SpriteFolder + "/CoolCircle.png";

    private const string DefaultModelName = "gemini-3.5-flash-lite";
    private const string MainMenuSceneName = "02_MainMenu";

    private const float TopBarHeight = 120f;
    private const float BottomPanelHeight = 132f;
    private const float BottomPanelMargin = 20f;
    private const float SidePadding = 28f;

    private static readonly Color HeaderSurface = new Color(0.973f, 0.976f, 0.980f, 0.94f);
    private static readonly Color CardSurface = Color.white;
    private static readonly Color CardBorder = HexColor("#D5DCE2");
    private static readonly Color TextPrimary = HexColor("#1E2623");
    private static readonly Color TextSecondary = HexColor("#5B6662");
    private static readonly Color BadgeBgGreen = HexColor("#E7EFE9");
    private static readonly Color BadgeTextGreen = HexColor("#2F5A36");
    private static readonly Color AccentGreen = HexColor("#689839");
    private static readonly Color AccentGreenBorder = HexColor("#45713B");
    private static readonly Color CoolBone = HexColor("#F1F3F5");

    private static TMP_FontAsset _font;
    private static Sprite _cardSprite;
    private static Sprite _cardBorderSprite;
    private static Sprite _pillSprite;
    private static Sprite _pillBorderSprite;
    private static Sprite _circleSprite;

    private struct SwitchRefs
    {
        public Button button;
        public Image track;
        public RectTransform ball;
        public TMP_Text label;
    }

    // RebuildMenu
    [MenuItem("Tools/EcoSort/Rebuild 03_MascotRag HUD & Mascot")]
    public static void RebuildMascotRagScene()
    {
        if (!File.Exists(ScenePath))
        {
            Debug.LogError($"[MascotRagSceneBuilder] Scene tidak ditemukan: '{ScenePath}'.");
            return;
        }

        CreateSceneBackup(ScenePath, "03_MascotRag");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) return;

        _font = LoadDefaultTmpFont();
        LoadUiSprites();
        EnsureSingleEventSystem();
        EnsurePointsManager();

        Camera arCam = FindVuforiaArCamera();
        GameObject mascotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (mascotPrefab == null)
        {
            Debug.LogError($"[MascotRagSceneBuilder] Prefab '{PrefabPath}' tidak ditemukan.");
            return;
        }

        // Hapus total HUD_Canvas lama agar tidak ada sisa komponen/referensi error masa lalu
        DestroyAllByName("HUD_Canvas");
        GameObject canvasObj = CreateFreshHudCanvas(arCam);
        RectTransform safeAreaRect = CreateFullStretchObject("SafeAreaRoot", canvasObj.transform).GetComponent<RectTransform>();

        (RectTransform topBarRect, Button backBtn, TMP_Text bannerText, TMP_Text pointsText) = BuildTopBar(safeAreaRect);
        SwitchRefs modeSwitch = BuildTopRightBallSwitch(safeAreaRect);

        RectTransform mascotSlotRect = BuildMascotSlot(safeAreaRect, mascotPrefab);
        (RectTransform bubbleRect, MascotBubble mascotBubble) = BuildCleanWhiteBubble(safeAreaRect);

        (GameObject bottomChatPanel, TMP_InputField inputField, Button sendButton) = BuildBottomChatPanel(safeAreaRect);
        (Button spawnToggleBtn, TMP_Text spawnToggleLabel, Button scanBtn) = BuildBottomActionButtons(safeAreaRect);

        Transform groundStage = FindVuforiaStageTransform();
        GameObject arMascotRoot = RebuildSingleArMascotRoot(groundStage, mascotPrefab);
        CleanupMissingScriptsInScene();

        WireControllers(
            canvasObj,
            backBtn, bannerText, pointsText,
            modeSwitch, mascotSlotRect, arMascotRoot,
            bubbleRect, mascotBubble,
            bottomChatPanel, inputField, sendButton,
            spawnToggleBtn, spawnToggleLabel, scanBtn, groundStage, arCam);

        Canvas.ForceUpdateCanvases();
        if (topBarRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(topBarRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(safeAreaRect);
        Canvas.ForceUpdateCanvases();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[MascotRagSceneBuilder] Clean rebuild 03_MascotRag selesai.");
    }

    // CleanCanvasAndMascot
    private static void DestroyAllByName(string objName)
    {
        GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == objName)
                Undo.DestroyObjectImmediate(all[i]);
        }
    }

    private static GameObject CreateFreshHudCanvas(Camera arCam)
    {
        GameObject canvasObj = new GameObject("HUD_Canvas", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(canvasObj, "Create HUD_Canvas");

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = arCam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = arCam;
        canvas.planeDistance = 1.5f;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        return canvasObj;
    }

    private static GameObject RebuildSingleArMascotRoot(Transform groundStage, GameObject mascotPrefab)
    {
        GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            string n = all[i].name;
            if (n == "AR_Mascot_RuntimeRoot" || n == "MascotPlaceholder_AR")
                Undo.DestroyObjectImmediate(all[i]);
        }

        GameObject root = new GameObject("AR_Mascot_RuntimeRoot");
        Undo.RegisterCreatedObjectUndo(root, "Create AR_Mascot_RuntimeRoot");
        if (groundStage != null) root.transform.SetParent(groundStage, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;

        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(mascotPrefab, root.transform);
        rig.name = "MascotPlaceholder";
        rig.transform.localPosition = Vector3.zero;
        rig.transform.localRotation = Quaternion.identity;
        rig.transform.localScale = Vector3.one * 0.35f;

        root.SetActive(false);
        return root;
    }

    // TopBarAndSwitch
    private static (RectTransform rect, Button backBtn, TMP_Text bannerText, TMP_Text pointsText) BuildTopBar(Transform parent)
    {
        GameObject topBar = CreateObject("TopBar", parent);
        RectTransform rt = topBar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, TopBarHeight);
        Image topBg = topBar.AddComponent<Image>();
        topBg.color = HeaderSurface;
        topBg.raycastTarget = false;

        HorizontalLayoutGroup hlg = topBar.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 20, 20);
        hlg.spacing = 12f; hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false;

        Button backBtn = CreatePillButton("BackButton", topBar.transform, "Kembali", CardSurface, CardBorder, TextPrimary, 23f, 164f, 68f);

        GameObject statusPill = CreateObject("StatusPill", topBar.transform);
        statusPill.AddComponent<LayoutElement>().flexibleWidth = 1f;
        Image sBg = statusPill.AddComponent<Image>();
        ApplySliced(sBg, _pillSprite, 64f / 62f, AccentGreen);
        sBg.raycastTarget = false;
        TMP_Text bannerText = CreateText("BannerText", statusPill.transform, "RAG Siap", 22f, FontStyles.Bold, CardSurface, TextAlignmentOptions.Center, false);
        StretchFull(bannerText.rectTransform, 12f, 0f);

        GameObject pointsPill = CreateObject("PointsPill", topBar.transform);
        LayoutElement pLe = pointsPill.AddComponent<LayoutElement>(); pLe.preferredWidth = 160f; pLe.preferredHeight = 62f;
        Image pBg = pointsPill.AddComponent<Image>();
        ApplySliced(pBg, _pillSprite, 64f / 62f, BadgeBgGreen);
        pBg.raycastTarget = false;
        TMP_Text pointsText = CreateText("PointsText", pointsPill.transform, "0 Poin", 22f, FontStyles.Bold, BadgeTextGreen, TextAlignmentOptions.Center, false);
        StretchFull(pointsText.rectTransform, 10f, 0f);

        return (rt, backBtn, bannerText, pointsText);
    }

    private static SwitchRefs BuildTopRightBallSwitch(Transform parent)
    {
        GameObject sw = CreateObject("ModeBallSwitch", parent);
        RectTransform rt = sw.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-SidePadding, -(TopBarHeight + 18f));
        rt.sizeDelta = new Vector2(204f, 74f);

        Image track = sw.AddComponent<Image>();
        ApplySliced(track, _pillSprite, 64f / 74f, AccentGreen);
        track.raycastTarget = true;
        AddBorder(sw.transform, _pillBorderSprite, AccentGreenBorder, 64f / 74f);

        TMP_Text label = CreateText("SwitchLabel", sw.transform, "Chat", 22f, FontStyles.Bold, CardSurface, TextAlignmentOptions.Center, false);
        StretchFull(label.rectTransform, 14f, 0f);

        GameObject ball = CreateObject("SwitchBall", sw.transform);
        RectTransform bRt = ball.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.5f); bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = new Vector2(-62f, 0f);
        bRt.sizeDelta = new Vector2(56f, 56f);
        Image bImg = ball.AddComponent<Image>();
        if (_circleSprite != null) bImg.sprite = _circleSprite;
        bImg.color = CardSurface;
        bImg.raycastTarget = false;

        Button btn = sw.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = track;
        sw.transform.SetAsLastSibling();

        return new SwitchRefs { button = btn, track = track, ball = bRt, label = label };
    }

    // MascotSlotAndBubble
    private static RectTransform BuildMascotSlot(Transform parent, GameObject mascotPrefab)
    {
        GameObject slot = CreateObject("MascotSlot", parent);
        RectTransform rt = slot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-330f, -540f);
        rt.sizeDelta = new Vector2(240f, 240f);

        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(mascotPrefab, slot.transform);
        rig.name = "MascotPlaceholder";
        // Z negatif agar berada di depan bidang Canvas pada Screen Space - Camera
        rig.transform.localPosition = new Vector3(0f, -65f, -90f);
        rig.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        rig.transform.localScale = Vector3.one * 115f;

        slot.SetActive(false);
        return rt;
    }

    private static (RectTransform rect, MascotBubble bubble) BuildCleanWhiteBubble(Transform parent)
    {
        GameObject root = CreateObject("MascotBubbleCard", parent);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 240f);
        rt.sizeDelta = new Vector2(780f, 210f);

        Image bg = root.AddComponent<Image>();
        ApplySliced(bg, _cardSprite, 1f, CardSurface);
        bg.raycastTarget = false;
        AddBorder(root.transform, _cardBorderSprite, CardBorder, 1f);

        TMP_Text text = CreateText("BubbleText", root.transform, "Halo! Aku Raku.", 28f, FontStyles.Normal, TextPrimary, TextAlignmentOptions.Center, true);
        StretchFull(text.rectTransform, 32f, 20f);

        MascotBubble bubble = root.AddComponent<MascotBubble>();
        SerializedObject so = new SerializedObject(bubble);
        SetObjRef(so, "bubbleRoot", root);
        SetObjRef(so, "bubbleText", text);
        SetObjRef(so, "layoutRoot", rt);
        so.ApplyModifiedPropertiesWithoutUndo();

        root.SetActive(false);
        return (rt, bubble);
    }

    // BottomPanelsAndButtons
    private static (GameObject panel, TMP_InputField inputField, Button sendButton) BuildBottomChatPanel(Transform parent)
    {
        GameObject panel = CreateObject("BottomChatPanel", parent);
        RectTransform pr = panel.GetComponent<RectTransform>();
        pr.anchorMin = new Vector2(0f, 0f); pr.anchorMax = new Vector2(1f, 0f); pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, BottomPanelMargin);
        pr.sizeDelta = new Vector2(-48f, BottomPanelHeight);

        Image panelBg = panel.AddComponent<Image>();
        ApplySliced(panelBg, _cardSprite, 1f, HeaderSurface);
        panelBg.raycastTarget = true;
        AddBorder(panel.transform, _cardBorderSprite, CardBorder, 1f);

        HorizontalLayoutGroup hlg = panel.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(18, 18, 18, 18); hlg.spacing = 12f; hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false;

        TMP_InputField input = CreateCompactInputField("InputField", panel.transform);
        Button sendBtn = CreatePillButton("SendButton", panel.transform, "Kirim", AccentGreen, AccentGreenBorder, CardSurface, 26f, 168f, 84f);
        return (panel, input, sendBtn);
    }

    private static (Button spawnBtn, TMP_Text spawnLabel, Button scanBtn) BuildBottomActionButtons(Transform parent)
    {
        Button spawnBtn = CreatePillButton("SpawnToggleButton", parent, "Spawn Maskot", CardSurface, AccentGreenBorder, BadgeTextGreen, 22f, 232f, 76f);
        RectTransform spRt = spawnBtn.GetComponent<RectTransform>();
        spRt.anchorMin = new Vector2(1f, 0f); spRt.anchorMax = new Vector2(1f, 0f); spRt.pivot = new Vector2(1f, 0f);
        spRt.anchoredPosition = new Vector2(-SidePadding, BottomPanelMargin + BottomPanelHeight + 16f);

        Button scanBtn = CreatePillButton("ScanButton", parent, "Scan", AccentGreen, AccentGreenBorder, CardSurface, 28f, 280f, 88f);
        RectTransform scRt = scanBtn.GetComponent<RectTransform>();
        scRt.anchorMin = new Vector2(0.5f, 0f); scRt.anchorMax = new Vector2(0.5f, 0f); scRt.pivot = new Vector2(0.5f, 0f);
        scRt.anchoredPosition = new Vector2(0f, 36f);
        scanBtn.gameObject.SetActive(false);

        return (spawnBtn, spawnBtn.GetComponentInChildren<TMP_Text>(true), scanBtn);
    }

    // WireControllers
    private static void WireControllers(
        GameObject canvasObj, Button backBtn, TMP_Text bannerText, TMP_Text pointsText,
        SwitchRefs modeSwitch, RectTransform mascotSlotRect, GameObject arMascotRoot,
        RectTransform bubbleRect, MascotBubble mascotBubble,
        GameObject bottomChatPanel, TMP_InputField inputField, Button sendButton,
        Button spawnToggleBtn, TMP_Text spawnToggleLabel, Button scanBtn, Transform groundStage, Camera arCam)
    {
        // Hapus duplikat controller lama di objek lain (kecuali GameController milik Vuforia)
        ArHudController hud = canvasObj.AddComponent<ArHudController>();
        SerializedObject hso = new SerializedObject(hud);
        SetObjRef(hso, "backButton", backBtn);
        SetObjRef(hso, "statusBadgeText", bannerText);
        SetObjRef(hso, "pointsText", pointsText);
        SetStringVal(hso, "mainMenuSceneName", MainMenuSceneName);
        hso.ApplyModifiedPropertiesWithoutUndo();

        WasteScanController scan = canvasObj.AddComponent<WasteScanController>();
        GeminiRagChatController chat = UnityEngine.Object.FindObjectOfType<GeminiRagChatController>(true) ?? canvasObj.AddComponent<GeminiRagChatController>();

        SerializedObject cso = new SerializedObject(chat);
        SetStringVal(cso, "modelName", DefaultModelName);
        SetStringVal(cso, "apiKey", string.Empty);
        SetObjRef(cso, "wasteScanController", scan);
        SetObjRef(cso, "inputField", inputField);
        SetObjRef(cso, "sendButton", sendButton);
        SetObjRef(cso, "bannerText", bannerText);
        SetObjRef(cso, "hudController", hud);
        SetObjRef(cso, "mascotBubble", mascotBubble);
        cso.ApplyModifiedPropertiesWithoutUndo();

        VuforiaMascotAnchor anchor = UnityEngine.Object.FindObjectOfType<VuforiaMascotAnchor>(true);

        SerializedObject sso = new SerializedObject(scan);
        SetStringVal(sso, "modelName", DefaultModelName);
        SetStringVal(sso, "apiKey", string.Empty);
        SetObjRef(sso, "hudCanvas", canvasObj.GetComponent<Canvas>());
        SetObjRef(sso, "arCamera", arCam);
        SetObjRef(sso, "modeSwitchButton", modeSwitch.button);
        SetObjRef(sso, "switchBallRect", modeSwitch.ball);
        SetObjRef(sso, "switchLabelText", modeSwitch.label);
        SetObjRef(sso, "switchTrackImage", modeSwitch.track);
        SetObjRef(sso, "vuforiaGroundStage", groundStage);
        SetObjRef(sso, "vuforiaMascotAnchor", anchor);
        SetObjRef(sso, "arMascotRoot", arMascotRoot);
        SetObjRef(sso, "mascotSlotObject", mascotSlotRect != null ? mascotSlotRect.gameObject : null);
        SetObjRef(sso, "mascotSlotRect", mascotSlotRect);
        SetObjRef(sso, "bubblePanelRect", bubbleRect);
        SetObjRef(sso, "mascotBubble", mascotBubble);
        SetObjRef(sso, "scanButton", scanBtn);
        SetObjRef(sso, "spawnToggleButton", spawnToggleBtn);
        SetObjRef(sso, "spawnToggleLabel", spawnToggleLabel);
        SetObjRef(sso, "bottomChatPanel", bottomChatPanel);
        SetObjRef(sso, "bannerText", bannerText);
        SetObjRef(sso, "chatController", chat);
        SetObjRef(sso, "hudController", hud);
        sso.ApplyModifiedPropertiesWithoutUndo();

        if (arMascotRoot != null)
        {
            MascotGestureManipulator gesture = arMascotRoot.AddComponent<MascotGestureManipulator>();
            SerializedObject gso = new SerializedObject(gesture);
            Transform childRig = arMascotRoot.transform.childCount > 0 ? arMascotRoot.transform.GetChild(0) : arMascotRoot.transform;
            SetObjRef(gso, "targetMascot", childRig);
            Behaviour idle = childRig.GetComponent<MascotIdleMotion>() ?? (Behaviour)childRig.GetComponent("FaceCamera");
            if (idle != null) SetObjRef(gso, "idleTurnBehaviour", idle);
            gso.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Helpers
    private static Camera FindVuforiaArCamera()
    {
        GameObject arCamObj = GameObject.Find("ARCamera") ?? GameObject.Find("AR Camera");
        if (arCamObj != null) { Camera c = arCamObj.GetComponent<Camera>(); if (c != null) return c; }
        return Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
    }

    private static void CleanupMissingScriptsInScene()
    {
        GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
        for (int i = 0; i < all.Length; i++) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(all[i]);
    }

    private static void CreateSceneBackup(string scenePath, string prefix) { try { if (!Directory.Exists(BackupFolder)) Directory.CreateDirectory(BackupFolder); File.Copy(scenePath, Path.Combine(BackupFolder, $"{prefix}_backup_{DateTime.Now:yyyyMMdd_HHmmss}.unity").Replace("\\", "/"), true); } catch { } }
    private static void LoadUiSprites() { _cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath); _cardBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardBorderSpritePath); _pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillSpritePath); _pillBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillBorderSpritePath); _circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath); }
    private static void EnsureSingleEventSystem() { EventSystem[] systems = UnityEngine.Object.FindObjectsOfType<EventSystem>(true); EventSystem primary = systems.Length > 0 ? systems[0] : new GameObject("EventSystem").AddComponent<EventSystem>(); for (int i = 1; i < systems.Length; i++) Undo.DestroyObjectImmediate(systems[i].gameObject); StandaloneInputModule legacy = primary.GetComponent<StandaloneInputModule>(); if (legacy != null) Undo.DestroyObjectImmediate(legacy); if (primary.GetComponent<InputSystemUIInputModule>() == null) Undo.AddComponent<InputSystemUIInputModule>(primary.gameObject); }
    private static void EnsurePointsManager() { if (UnityEngine.Object.FindObjectOfType<LocalPointsManager>(true) == null) new GameObject("LocalPointsManager").AddComponent<LocalPointsManager>(); }
    private static Transform FindVuforiaStageTransform() => (GameObject.Find("GroundPlaneStage") ?? GameObject.Find("Ground Plane Stage"))?.transform;
    private static Button CreatePillButton(string name, Transform parent, string labelText, Color bgColor, Color borderColor, Color textColor, float fontSize, float width, float height) { GameObject obj = CreateObject(name, parent); LayoutElement le = obj.AddComponent<LayoutElement>(); le.preferredWidth = width; le.preferredHeight = height; Image bg = obj.AddComponent<Image>(); ApplySliced(bg, _pillSprite, 64f / height, bgColor); AddBorder(obj.transform, _pillBorderSprite, borderColor, 64f / height); TMP_Text label = CreateText("Label", obj.transform, labelText, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, false); StretchFull(label.rectTransform, 10f, 0f); Button btn = obj.AddComponent<Button>(); btn.transition = Selectable.Transition.None; btn.targetGraphic = bg; return btn; }
    private static TMP_InputField CreateCompactInputField(string name, Transform parent) { GameObject obj = CreateObject(name, parent); LayoutElement le = obj.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredHeight = 84f; Image bg = obj.AddComponent<Image>(); ApplySliced(bg, _cardSprite, 1.25f, CoolBone); AddBorder(obj.transform, _cardBorderSprite, CardBorder, 1.25f); GameObject textArea = CreateFullStretchObject("Text Area", obj.transform); RectTransform taRt = textArea.GetComponent<RectTransform>(); taRt.offsetMin = new Vector2(20f, 10f); taRt.offsetMax = new Vector2(-20f, -10f); textArea.AddComponent<RectMask2D>(); TMP_Text ph = CreateText("Placeholder", textArea.transform, "Tanya soal pilah sampah...", 23f, FontStyles.Italic, TextSecondary, TextAlignmentOptions.MidlineLeft, false); StretchFull(ph.rectTransform); TMP_Text text = CreateText("Text", textArea.transform, "", 25f, FontStyles.Normal, TextPrimary, TextAlignmentOptions.MidlineLeft, false); StretchFull(text.rectTransform); TMP_InputField field = obj.AddComponent<TMP_InputField>(); field.textViewport = taRt; field.textComponent = text; field.placeholder = ph; field.pointSize = 25f; return field; }
    private static void AddBorder(Transform parent, Sprite sprite, Color color, float ppuMult) { if (sprite == null) return; GameObject border = CreateFullStretchObject("Border", parent); border.AddComponent<LayoutElement>().ignoreLayout = true; Image bi = border.AddComponent<Image>(); ApplySliced(bi, sprite, ppuMult, color); bi.raycastTarget = false; }
    private static void ApplySliced(Image img, Sprite sprite, float ppuMult, Color color) { if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppuMult; } img.color = color; }
    private static void SetObjRef(SerializedObject so, string prop, UnityEngine.Object v) { SerializedProperty p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = v; }
    private static void SetStringVal(SerializedObject so, string prop, string v) { SerializedProperty p = so.FindProperty(prop); if (p != null) p.stringValue = v; }
    private static GameObject CreateObject(string name, Transform parent) { GameObject o = new GameObject(name, typeof(RectTransform)); o.transform.SetParent(parent, false); return o; }
    private static GameObject CreateFullStretchObject(string name, Transform parent) { GameObject o = CreateObject(name, parent); StretchFull(o.GetComponent<RectTransform>()); return o; }
    private static void StretchFull(RectTransform rt, float px = 0f, float py = 0f) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(px, py); rt.offsetMax = new Vector2(-px, -py); }
    private static TMP_Text CreateText(string name, Transform parent, string content, float size, FontStyles style, Color color, TextAlignmentOptions align, bool wrap) { GameObject o = CreateObject(name, parent); TextMeshProUGUI t = o.AddComponent<TextMeshProUGUI>(); if (_font != null) t.font = _font; t.text = content; t.fontSize = size; t.fontStyle = style; t.color = color; t.alignment = align; t.enableWordWrapping = wrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; return t; }
    private static TMP_FontAsset LoadDefaultTmpFont() => TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null ? TMP_Settings.defaultFontAsset : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
    private static Color HexColor(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
}