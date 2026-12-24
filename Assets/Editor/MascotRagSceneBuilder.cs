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
    private const string MaterialFolder = "Assets/Materials/Mascot";
    private const string PrefabPath = "Assets/Prefabs/MascotPlaceholder.prefab";

    private const string CardSpritePath = SpriteFolder + "/CoolCard.png";
    private const string CardBorderSpritePath = SpriteFolder + "/CoolCardBorder.png";
    private const string PillSpritePath = SpriteFolder + "/CoolPill.png";
    private const string PillBorderSpritePath = SpriteFolder + "/CoolPillBorder.png";

    private const string DefaultModelName = "gemini-3.5-flash-lite";
    private const string MainMenuSceneName = "02_MainMenu";

    private const float TopBarHeight = 116f;
    private const float BottomPanelHeight = 128f;
    private const float BottomPanelMargin = 18f;
    private const float ControlsRowHeight = 76f;
    private const float ControlsRowGap = 14f;
    private const float SidePadding = 28f;

    private static readonly Color CoolBone = HexColor("#F1F3F5");
    private static readonly Color MutedSlate = HexColor("#CBD5E1");
    private static readonly Color TopBarBg = new Color(0.09f, 0.12f, 0.11f, 0.86f);
    private static readonly Color PanelBg = new Color(0.09f, 0.12f, 0.11f, 0.88f);
    private static readonly Color CardBg = new Color(0.14f, 0.18f, 0.16f, 0.92f);
    private static readonly Color BorderCool = new Color(0.835f, 0.863f, 0.886f, 0.45f);
    private static readonly Color BadgeBgGreen = new Color(0.18f, 0.49f, 0.20f, 0.92f);
    private static readonly Color AccentLeaf = HexColor("#2E7D32");
    private static readonly Color AccentLeafBorder = HexColor("#45713B");
    private static readonly Color CancelBg = new Color(0.24f, 0.16f, 0.15f, 0.92f);
    private static readonly Color VisorDark = HexColor("#141918");
    private static readonly Color EyeEmissive = HexColor("#7CFF8E");

    private static TMP_FontAsset _font;
    private static Sprite _cardSprite;
    private static Sprite _cardBorderSprite;
    private static Sprite _pillSprite;
    private static Sprite _pillBorderSprite;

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

        GameObject mascotPrefab = EnsureMascotPlaceholderPrefab();
        GameObject canvasObj = EnsureHudCanvas();
        RectTransform safeAreaRect = EnsureSafeAreaRoot(canvasObj.transform);

        (RectTransform topBarRect, Button backBtn, TMP_Text bannerText, TMP_Text pointsText) = BuildCompactTopBar(safeAreaRect);
        RectTransform mascotSlotRect = BuildMascotSlotHidden(safeAreaRect, mascotPrefab);
        MascotBubble mascotBubble = BuildDetachedMascotBubble(safeAreaRect);
        (GameObject bottomChatPanel, TMP_InputField inputField, Button sendButton) = BuildCompactBottomChatPanel(safeAreaRect);
        var controls = BuildCompactScanControls(safeAreaRect);

        Transform groundStage = FindVuforiaStageTransform();
        GameObject arMascotRoot = EnsureHiddenArMascotRoot(groundStage, mascotPrefab);

        WireControllers(
            canvasObj,
            backBtn, bannerText, pointsText,
            mascotSlotRect, arMascotRoot, mascotBubble,
            bottomChatPanel, inputField, sendButton,
            controls, groundStage);

        Canvas.ForceUpdateCanvases();
        if (topBarRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(topBarRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(safeAreaRect);
        Canvas.ForceUpdateCanvases();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[MascotRagSceneBuilder] 03_MascotRag siap: start hidden, tombol terpisah, bubble detached.");
    }

    // ExportPrefab
    [MenuItem("Tools/EcoSort/Export MascotPlaceholder Prefab")]
    public static GameObject EnsureMascotPlaceholderPrefab()
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(MaterialFolder);

        var mats = new Dictionary<string, Material>
        {
            ["bone"] = SaveOrUpdateMaterial("Mascot_Bone", CoolBone, false),
            ["leaf"] = SaveOrUpdateMaterial("Mascot_Leaf", AccentLeaf, false),
            ["visor"] = SaveOrUpdateMaterial("Mascot_Visor", VisorDark, false),
            ["eye"] = SaveOrUpdateMaterial("Mascot_Eye", EyeEmissive, true)
        };

        GameObject rig = BuildCleanMascotRig(mats);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rig, PrefabPath);
        UnityEngine.Object.DestroyImmediate(rig);
        AssetDatabase.SaveAssets();
        return prefab != null ? prefab : AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    // HUDBuilders
    private static (RectTransform rect, Button backBtn, TMP_Text bannerText, TMP_Text pointsText) BuildCompactTopBar(Transform parent)
    {
        GameObject topBar = CreateObject("TopBar", parent);
        RectTransform rt = topBar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, TopBarHeight);

        Image bg = topBar.AddComponent<Image>();
        ApplySliced(bg, _cardSprite, 1f, TopBarBg);
        bg.raycastTarget = false;

        HorizontalLayoutGroup hlg = topBar.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset((int)SidePadding, (int)SidePadding, 18, 18);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Button backBtn = CreatePillButton("BackButton", topBar.transform, "Kembali", CardBg, BorderCool, CoolBone, 23f, 168f, 66f);

        GameObject statusPill = CreateObject("StatusPill", topBar.transform);
        statusPill.AddComponent<LayoutElement>().flexibleWidth = 1f;
        Image sBg = statusPill.AddComponent<Image>();
        ApplySliced(sBg, _pillSprite, 64f / 60f, BadgeBgGreen);
        sBg.raycastTarget = false;
        AddBorder(statusPill.transform, _pillBorderSprite, BorderCool, 64f / 60f);

        TMP_Text bannerText = CreateText("BannerText", statusPill.transform, "RAG Siap", 22f, FontStyles.Bold, CoolBone, TextAlignmentOptions.Center, false);
        StretchFull(bannerText.rectTransform, 14f, 0f);

        GameObject pointsPill = CreateObject("PointsPill", topBar.transform);
        LayoutElement pLe = pointsPill.AddComponent<LayoutElement>();
        pLe.preferredWidth = 170f;
        pLe.minWidth = 148f;
        pLe.preferredHeight = 60f;
        Image pBg = pointsPill.AddComponent<Image>();
        ApplySliced(pBg, _pillSprite, 64f / 60f, CardBg);
        pBg.raycastTarget = false;
        AddBorder(pointsPill.transform, _pillBorderSprite, AccentLeafBorder, 64f / 60f);

        TMP_Text pointsText = CreateText("PointsText", pointsPill.transform, "0 Poin", 23f, FontStyles.Bold, CoolBone, TextAlignmentOptions.Center, false);
        StretchFull(pointsText.rectTransform, 10f, 0f);

        return (rt, backBtn, bannerText, pointsText);
    }

    private static RectTransform BuildMascotSlotHidden(Transform parent, GameObject mascotPrefab)
    {
        GameObject slot = CreateObject("MascotSlot", parent);
        RectTransform slotRt = slot.GetComponent<RectTransform>();
        slotRt.anchorMin = new Vector2(0.5f, 0.5f);
        slotRt.anchorMax = new Vector2(0.5f, 0.5f);
        slotRt.pivot = new Vector2(0.5f, 0.5f);
        slotRt.anchoredPosition = new Vector2(0f, 160f);
        slotRt.sizeDelta = new Vector2(320f, 320f);

        if (mascotPrefab != null)
        {
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(mascotPrefab, slot.transform);
            rig.name = "MascotPlaceholder";
            rig.transform.localPosition = new Vector3(0f, -54f, 0f);
            rig.transform.localScale = Vector3.one * 96f;
        }

        slot.SetActive(false);
        return slotRt;
    }

    private static MascotBubble BuildDetachedMascotBubble(Transform safeAreaParent)
    {
        GameObject bubbleRoot = CreateObject("MascotBubblePanel", safeAreaParent);
        RectTransform bubRt = bubbleRoot.GetComponent<RectTransform>();
        bubRt.anchorMin = new Vector2(0f, 0f);
        bubRt.anchorMax = new Vector2(1f, 0f);
        bubRt.pivot = new Vector2(0.5f, 0f);
        bubRt.anchoredPosition = new Vector2(0f, BottomPanelMargin + BottomPanelHeight + ControlsRowGap + ControlsRowHeight + 18f);
        bubRt.sizeDelta = new Vector2(-64f, 128f);

        Image bubBg = bubbleRoot.AddComponent<Image>();
        ApplySliced(bubBg, _cardSprite, 1f, CardBg);
        bubBg.raycastTarget = false;
        AddBorder(bubbleRoot.transform, _cardBorderSprite, AccentLeaf, 1f);

        VerticalLayoutGroup vlg = bubbleRoot.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 28, 22, 22);
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = bubbleRoot.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text bubbleText = CreateText("BubbleText", bubbleRoot.transform, "Haloo! Siap bantu pilah sampah.", 27f, FontStyles.Normal, CoolBone, TextAlignmentOptions.Center, true);
        bubbleText.overflowMode = TextOverflowModes.Overflow;

        MascotBubble bubble = bubbleRoot.AddComponent<MascotBubble>();
        SerializedObject bso = new SerializedObject(bubble);
        SetObjRef(bso, "bubbleRoot", bubbleRoot);
        SetObjRef(bso, "bubbleText", bubbleText);
        SetObjRef(bso, "layoutRoot", bubRt);
        bso.ApplyModifiedPropertiesWithoutUndo();

        bubbleRoot.SetActive(false);
        return bubble;
    }

    private static (GameObject panel, TMP_InputField inputField, Button sendButton) BuildCompactBottomChatPanel(Transform parent)
    {
        GameObject panel = CreateObject("BottomChatPanel", parent);
        RectTransform pr = panel.GetComponent<RectTransform>();
        pr.anchorMin = new Vector2(0f, 0f);
        pr.anchorMax = new Vector2(1f, 0f);
        pr.pivot = new Vector2(0.5f, 0f);
        pr.anchoredPosition = new Vector2(0f, BottomPanelMargin);
        pr.sizeDelta = new Vector2(-48f, BottomPanelHeight);

        Image panelBg = panel.AddComponent<Image>();
        ApplySliced(panelBg, _cardSprite, 1f, PanelBg);
        panelBg.raycastTarget = true;
        AddBorder(panel.transform, _cardBorderSprite, BorderCool, 1f);

        HorizontalLayoutGroup hlg = panel.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(18, 18, 18, 18);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        TMP_InputField inputField = CreateCompactInputField("InputField", panel.transform);
        Button sendButton = CreatePillButton("SendButton", panel.transform, "Kirim", AccentLeaf, AccentLeafBorder, CoolBone, 26f, 168f, 84f);

        return (panel, inputField, sendButton);
    }

    private struct ScanControlsRefs
    {
        public Button modeToggle;
        public TMP_Text modeLabel;
        public Button cancelFraming;
        public Button spawnToggle;
        public TMP_Text spawnLabel;
        public Button scan;
    }

    private static ScanControlsRefs BuildCompactScanControls(Transform parent)
    {
        GameObject row = CreateObject("ScanControlsRow", parent);
        RectTransform rr = row.GetComponent<RectTransform>();
        rr.anchorMin = new Vector2(0f, 0f);
        rr.anchorMax = new Vector2(1f, 0f);
        rr.pivot = new Vector2(0.5f, 0f);
        rr.anchoredPosition = new Vector2(0f, BottomPanelMargin + BottomPanelHeight + ControlsRowGap);
        rr.sizeDelta = new Vector2(-48f, ControlsRowHeight);

        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Button modeBtn = CreatePillButton("ModeToggleButton", row.transform, "Framing", CardBg, BorderCool, CoolBone, 21f, 172f, ControlsRowHeight);
        Button cancelBtn = CreatePillButton("CancelFramingButton", row.transform, "Batal", CancelBg, BorderCool, CoolBone, 21f, 128f, ControlsRowHeight);
        cancelBtn.gameObject.SetActive(false);

        GameObject spacer = CreateObject("Spacer", row.transform);
        spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;

        Button spawnBtn = CreatePillButton("SpawnToggleButton", row.transform, "Spawn Maskot", CardBg, AccentLeafBorder, CoolBone, 21f, 224f, ControlsRowHeight);
        Button scanBtn = CreatePillButton("ScanButton", row.transform, "Scan", AccentLeaf, AccentLeafBorder, CoolBone, 24f, 168f, ControlsRowHeight);

        return new ScanControlsRefs
        {
            modeToggle = modeBtn,
            modeLabel = modeBtn.GetComponentInChildren<TMP_Text>(true),
            cancelFraming = cancelBtn,
            spawnToggle = spawnBtn,
            spawnLabel = spawnBtn.GetComponentInChildren<TMP_Text>(true),
            scan = scanBtn
        };
    }

    private static GameObject EnsureHiddenArMascotRoot(Transform groundStage, GameObject mascotPrefab)
    {
        Transform parent = groundStage;
        GameObject root = GameObject.Find("AR_Mascot_RuntimeRoot");
        if (root == null)
        {
            root = new GameObject("AR_Mascot_RuntimeRoot");
            Undo.RegisterCreatedObjectUndo(root, "Create AR_Mascot_RuntimeRoot");
        }
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;

        if (mascotPrefab != null && root.transform.childCount == 0)
        {
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(mascotPrefab, root.transform);
            rig.name = "MascotPlaceholder";
            rig.transform.localPosition = Vector3.zero;
            rig.transform.localScale = Vector3.one * 0.35f;
        }

        root.SetActive(false);
        return root;
    }

    // WireControllers
    private static void WireControllers(
        GameObject canvasObj,
        Button backBtn, TMP_Text bannerText, TMP_Text pointsText,
        RectTransform mascotSlotRect, GameObject arMascotRoot, MascotBubble mascotBubble,
        GameObject bottomChatPanel, TMP_InputField inputField, Button sendButton,
        ScanControlsRefs controls, Transform groundStage)
    {
        ArHudController hud = canvasObj.GetComponent<ArHudController>();
        if (hud == null) hud = Undo.AddComponent<ArHudController>(canvasObj);
        SerializedObject hso = new SerializedObject(hud);
        SetObjRef(hso, "backButton", backBtn);
        SetObjRef(hso, "statusBadgeText", bannerText);
        SetObjRef(hso, "pointsText", pointsText);
        SetStringVal(hso, "mainMenuSceneName", MainMenuSceneName);
        hso.ApplyModifiedPropertiesWithoutUndo();

        GeminiRagChatController chat = UnityEngine.Object.FindObjectOfType<GeminiRagChatController>(true);
        if (chat == null) chat = Undo.AddComponent<GeminiRagChatController>(canvasObj);
        SerializedObject cso = new SerializedObject(chat);
        SetStringVal(cso, "modelName", DefaultModelName);
        SetStringVal(cso, "apiKey", string.Empty);
        SetObjRef(cso, "inputField", inputField);
        SetObjRef(cso, "sendButton", sendButton);
        SetObjRef(cso, "bannerText", bannerText);
        SetObjRef(cso, "hudController", hud);
        SetObjRef(cso, "mascotBubble", mascotBubble);
        cso.ApplyModifiedPropertiesWithoutUndo();

        VuforiaMascotAnchor anchor = UnityEngine.Object.FindObjectOfType<VuforiaMascotAnchor>(true);

        WasteScanController scan = UnityEngine.Object.FindObjectOfType<WasteScanController>(true);
        if (scan == null) scan = Undo.AddComponent<WasteScanController>(canvasObj);
        SerializedObject sso = new SerializedObject(scan);
        SetStringVal(sso, "modelName", DefaultModelName);
        SetStringVal(sso, "apiKey", string.Empty);
        SetObjRef(sso, "vuforiaGroundStage", groundStage);
        SetObjRef(sso, "vuforiaMascotAnchor", anchor);
        SetObjRef(sso, "arMascotRoot", arMascotRoot);
        SetObjRef(sso, "mascotSlotObject", mascotSlotRect != null ? mascotSlotRect.gameObject : null);
        SetObjRef(sso, "mascotSlotRect", mascotSlotRect);
        SetObjRef(sso, "spawnToggleButton", controls.spawnToggle);
        SetObjRef(sso, "spawnToggleLabel", controls.spawnLabel);
        SetObjRef(sso, "modeToggleButton", controls.modeToggle);
        SetObjRef(sso, "modeToggleLabel", controls.modeLabel);
        SetObjRef(sso, "cancelFramingButton", controls.cancelFraming);
        SetObjRef(sso, "scanButton", controls.scan);
        SetObjRef(sso, "bottomChatPanel", bottomChatPanel);
        SetObjRef(sso, "mascotBubble", mascotBubble);
        SetObjRef(sso, "bannerText", bannerText);
        SetObjRef(sso, "chatController", chat);
        SetObjRef(sso, "hudController", hud);
        sso.ApplyModifiedPropertiesWithoutUndo();
    }

    // RigAndHelpers
    private static Material SaveOrUpdateMaterial(string matName, Color color, bool emissive)
    {
        string path = $"{MaterialFolder}/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find(emissive ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Unlit/Color")
            ?? Shader.Find("Standard");

        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        else if (mat.shader != shader) mat.shader = shader;

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (emissive && mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", color * 1.4f); }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject BuildCleanMascotRig(Dictionary<string, Material> mats)
    {
        GameObject root = new GameObject("MascotPlaceholder");
        GameObject body = CreateMeshPart("Body", PrimitiveType.Cylinder, root.transform, mats["leaf"]);
        body.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        body.transform.localScale = new Vector3(0.62f, 0.36f, 0.50f);

        GameObject chest = CreateMeshPart("ChestPanel", PrimitiveType.Cube, root.transform, mats["bone"]);
        chest.transform.localPosition = new Vector3(0f, 0.46f, 0.22f);
        chest.transform.localScale = new Vector3(0.32f, 0.28f, 0.10f);

        GameObject head = CreateMeshPart("Head", PrimitiveType.Sphere, root.transform, mats["bone"]);
        head.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        head.transform.localScale = new Vector3(0.86f, 0.72f, 0.76f);

        GameObject visor = CreateMeshPart("Visor", PrimitiveType.Cube, head.transform, mats["visor"]);
        visor.transform.localPosition = new Vector3(0f, 0.04f, 0.36f);
        visor.transform.localScale = new Vector3(0.72f, 0.42f, 0.28f);

        GameObject eyeL = CreateMeshPart("EyeLeft", PrimitiveType.Sphere, visor.transform, mats["eye"]);
        eyeL.transform.localPosition = new Vector3(-0.22f, 0.02f, 0.48f);
        eyeL.transform.localScale = new Vector3(0.18f, 0.28f, 0.10f);

        GameObject eyeR = CreateMeshPart("EyeRight", PrimitiveType.Sphere, visor.transform, mats["eye"]);
        eyeR.transform.localPosition = new Vector3(0.22f, 0.02f, 0.48f);
        eyeR.transform.localScale = new Vector3(0.18f, 0.28f, 0.10f);

        GameObject earL = CreateMeshPart("EarLeft", PrimitiveType.Capsule, head.transform, mats["leaf"]);
        earL.transform.localPosition = new Vector3(-0.46f, 0.26f, 0f);
        earL.transform.localRotation = Quaternion.Euler(0f, 0f, 22f);
        earL.transform.localScale = new Vector3(0.22f, 0.26f, 0.22f);

        GameObject earR = CreateMeshPart("EarRight", PrimitiveType.Capsule, head.transform, mats["leaf"]);
        earR.transform.localPosition = new Vector3(0.46f, 0.26f, 0f);
        earR.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);
        earR.transform.localScale = new Vector3(0.22f, 0.26f, 0.22f);

        GameObject armL = CreateMeshPart("ArmLeft", PrimitiveType.Capsule, root.transform, mats["bone"]);
        armL.transform.localPosition = new Vector3(-0.42f, 0.48f, 0f);
        armL.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
        armL.transform.localScale = new Vector3(0.18f, 0.24f, 0.18f);

        GameObject armR = CreateMeshPart("ArmRight", PrimitiveType.Capsule, root.transform, mats["bone"]);
        armR.transform.localPosition = new Vector3(0.42f, 0.48f, 0f);
        armR.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        armR.transform.localScale = new Vector3(0.18f, 0.24f, 0.18f);
        return root;
    }

    private static GameObject CreateMeshPart(string name, PrimitiveType type, Transform parent, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        Collider col = obj.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) { mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
        return obj;
    }

    private static void CreateSceneBackup(string scenePath, string prefix)
    {
        try { if (!Directory.Exists(BackupFolder)) Directory.CreateDirectory(BackupFolder); File.Copy(scenePath, Path.Combine(BackupFolder, $"{prefix}_backup_{DateTime.Now:yyyyMMdd_HHmmss}.unity").Replace("\\", "/"), true); }
        catch (Exception ex) { Debug.LogWarning($"[MascotRagSceneBuilder] Backup gagal: {ex.Message}"); }
    }

    private static void LoadUiSprites()
    {
        _cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath);
        _cardBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardBorderSpritePath);
        _pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillSpritePath);
        _pillBorderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillBorderSpritePath);
    }

    private static void EnsureSingleEventSystem()
    {
        EventSystem[] systems = UnityEngine.Object.FindObjectsOfType<EventSystem>(true);
        EventSystem primary = systems.Length > 0 ? systems[0] : new GameObject("EventSystem").AddComponent<EventSystem>();
        if (systems.Length == 0) Undo.RegisterCreatedObjectUndo(primary.gameObject, "Create EventSystem");
        for (int i = 1; i < systems.Length; i++) Undo.DestroyObjectImmediate(systems[i].gameObject);

        StandaloneInputModule legacy = primary.GetComponent<StandaloneInputModule>();
        if (legacy != null) Undo.DestroyObjectImmediate(legacy);
        if (primary.GetComponent<InputSystemUIInputModule>() == null) Undo.AddComponent<InputSystemUIInputModule>(primary.gameObject);
    }

    private static void EnsurePointsManager()
    {
        if (UnityEngine.Object.FindObjectOfType<LocalPointsManager>(true) == null)
        {
            GameObject go = new GameObject("LocalPointsManager");
            Undo.RegisterCreatedObjectUndo(go, "Create LocalPointsManager");
            go.AddComponent<LocalPointsManager>();
        }
    }

    private static GameObject EnsureHudCanvas()
    {
        GameObject existing = GameObject.Find("HUD_Canvas");
        GameObject canvasObj = existing != null ? existing : new GameObject("HUD_Canvas", typeof(RectTransform));
        if (existing == null) Undo.RegisterCreatedObjectUndo(canvasObj, "Create HUD_Canvas");

        Canvas canvas = canvasObj.GetComponent<Canvas>() ?? Undo.AddComponent<Canvas>(canvasObj);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>() ?? Undo.AddComponent<CanvasScaler>(canvasObj);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (canvasObj.GetComponent<GraphicRaycaster>() == null) Undo.AddComponent<GraphicRaycaster>(canvasObj);
        return canvasObj;
    }

    private static RectTransform EnsureSafeAreaRoot(Transform canvasTransform)
    {
        Transform existing = canvasTransform.Find("SafeAreaRoot");
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        GameObject safeAreaObj = CreateFullStretchObject("SafeAreaRoot", canvasTransform);
        Undo.RegisterCreatedObjectUndo(safeAreaObj, "Create SafeAreaRoot");
        return safeAreaObj.GetComponent<RectTransform>();
    }

    private static Transform FindVuforiaStageTransform() =>
        (GameObject.Find("GroundPlaneStage") ?? GameObject.Find("Ground Plane Stage"))?.transform;

    private static Button CreatePillButton(string name, Transform parent, string labelText, Color bgColor, Color borderColor, Color textColor, float fontSize, float width, float height)
    {
        GameObject obj = CreateObject(name, parent);
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.preferredWidth = width; le.minWidth = width * 0.8f; le.preferredHeight = height; le.minHeight = height;

        Image bg = obj.AddComponent<Image>();
        ApplySliced(bg, _pillSprite, 64f / height, bgColor);
        AddBorder(obj.transform, _pillBorderSprite, borderColor, 64f / height);

        TMP_Text label = CreateText("Label", obj.transform, labelText, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, false);
        StretchFull(label.rectTransform, 10f, 0f);

        Button btn = obj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = bg;
        return btn;
    }

    private static TMP_InputField CreateCompactInputField(string name, Transform parent)
    {
        GameObject obj = CreateObject(name, parent);
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f; le.preferredHeight = 84f; le.minHeight = 84f;

        Image bg = obj.AddComponent<Image>();
        ApplySliced(bg, _cardSprite, 1.25f, CardBg);
        AddBorder(obj.transform, _cardBorderSprite, BorderCool, 1.25f);

        GameObject textArea = CreateFullStretchObject("Text Area", obj.transform);
        RectTransform taRt = textArea.GetComponent<RectTransform>();
        taRt.offsetMin = new Vector2(20f, 10f); taRt.offsetMax = new Vector2(-20f, -10f);
        textArea.AddComponent<RectMask2D>();

        TMP_Text placeholder = CreateText("Placeholder", textArea.transform, "Tanya soal pilah sampah...", 23f, FontStyles.Italic, MutedSlate, TextAlignmentOptions.MidlineLeft, false);
        StretchFull(placeholder.rectTransform);
        TMP_Text text = CreateText("Text", textArea.transform, "", 25f, FontStyles.Normal, CoolBone, TextAlignmentOptions.MidlineLeft, false);
        StretchFull(text.rectTransform);

        TMP_InputField field = obj.AddComponent<TMP_InputField>();
        field.textViewport = taRt; field.textComponent = text; field.placeholder = placeholder; field.pointSize = 25f;
        return field;
    }

    private static void AddBorder(Transform parent, Sprite sprite, Color color, float ppuMult)
    {
        if (sprite == null) return;
        GameObject border = CreateFullStretchObject("Border", parent);
        border.AddComponent<LayoutElement>().ignoreLayout = true;
        Image bi = border.AddComponent<Image>();
        ApplySliced(bi, sprite, ppuMult, color);
        bi.raycastTarget = false;
    }

    private static void ApplySliced(Image img, Sprite sprite, float ppuMult, Color color)
    {
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppuMult; }
        img.color = color;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++) { string next = current + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]); current = next; }
    }

    private static void SetObjRef(SerializedObject so, string prop, UnityEngine.Object v) { SerializedProperty p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = v; }
    private static void SetStringVal(SerializedObject so, string prop, string v) { SerializedProperty p = so.FindProperty(prop); if (p != null) p.stringValue = v; }
    private static GameObject CreateObject(string name, Transform parent) { GameObject o = new GameObject(name, typeof(RectTransform)); o.transform.SetParent(parent, false); return o; }
    private static GameObject CreateFullStretchObject(string name, Transform parent) { GameObject o = CreateObject(name, parent); StretchFull(o.GetComponent<RectTransform>()); return o; }
    private static void StretchFull(RectTransform rt, float px = 0f, float py = 0f) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(px, py); rt.offsetMax = new Vector2(-px, -py); }

    private static TMP_Text CreateText(string name, Transform parent, string content, float size, FontStyles style, Color color, TextAlignmentOptions align, bool wrap)
    {
        GameObject obj = CreateObject(name, parent);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (_font != null) tmp.font = _font;
        tmp.text = content; tmp.fontSize = size; tmp.fontStyle = style; tmp.color = color;
        tmp.alignment = align; tmp.enableWordWrapping = wrap; tmp.overflowMode = TextOverflowModes.Overflow; tmp.raycastTarget = false;
        return tmp;
    }

    private static TMP_FontAsset LoadDefaultTmpFont() =>
        TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null
            ? TMP_Settings.defaultFontAsset
            : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

    private static Color HexColor(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
}