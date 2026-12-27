using UnityEngine;
using UnityEngine.UI;

// Memasang model 3D Raku ke root MascotPlaceholder saat runtime.
//
// Sengaja runtime, bukan mengubah scene atau prefab, supaya integrasi ini
// bisa dikembangkan dan dites di Unity 6 tetapi file yang dipush tetap
// kompatibel dengan Unity 2022.3 milik anggota kelompok lain.
public static class MascotModelAttacher
{
    private const string ModelResourcePath = "Mascot/raku";
    private const string TextureResourcePath = "Mascot/raku";
    private const string ControllerResourcePath = "Mascot/MascotAnimator";
    private const string ModelRootName = "MascotModel";
    private const float TargetHeightMeters = 0.33f;

    // Satu-satunya Raku yang hidup di scene. Jalur Ground Plane dan
    // tombol Spawn Maskot memakai instance yang sama, jadi tap atau
    // klik berulang memindahkan Raku, bukan menggandakannya.
    private static GameObject _sharedMascot;

    public static GameObject GetOrCreateMascot(GameObject mascotPrefab)
    {
        if (_sharedMascot != null) return _sharedMascot;
        if (mascotPrefab == null) return null;

        _sharedMascot = Object.Instantiate(mascotPrefab);
        _sharedMascot.name = "Raku";
        return _sharedMascot;
    }

    // Rotasi yaw supaya wajah Raku menghadap kamera. Model sumber
    // menghadap sumbu +Z lokal, jadi +Z root diarahkan ke kamera.
    public static Quaternion FaceCameraRotation(Camera cam, Vector3 mascotPosition)
    {
        if (cam == null) return Quaternion.identity;

        Vector3 toCamera = cam.transform.position - mascotPosition;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < 0.0001f) return Quaternion.identity;

        return Quaternion.LookRotation(toCamera.normalized, Vector3.up);
    }

    public static MascotAnimationController Attach(GameObject mascotRoot)
    {
        if (mascotRoot == null) return null;

        ResizeBubble(mascotRoot);

        Transform existing = mascotRoot.transform.Find(ModelRootName);
        if (existing != null)
        {
            SetLayerRecursively(existing.gameObject, mascotRoot.layer);
            return existing.GetComponent<MascotAnimationController>();
        }

        GameObject modelPrefab = Resources.Load<GameObject>(ModelResourcePath);
        if (modelPrefab == null)
        {
            Debug.LogWarning(
                "[Mascot] Model Raku tidak ditemukan di Resources/" + ModelResourcePath +
                ". Placeholder kubus tetap dipakai.");
            return null;
        }

        GameObject model = Object.Instantiate(modelPrefab, mascotRoot.transform);
        model.name = ModelRootName;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        // Samakan layer model dengan parent-nya (misal Layer UI untuk UICamera di Mode Scan)
        SetLayerRecursively(model, mascotRoot.layer);

        ApplyAtlasMaterial(model);
        Normalize(model.transform, mascotRoot.transform);

        // Model berhasil dipasang, sembunyikan semua mesh placeholder lama.
        for (int i = 0; i < mascotRoot.transform.childCount; i++)
        {
            Transform child = mascotRoot.transform.GetChild(i);
            if (child.name == ModelRootName || child.name == "BubbleCanvas") continue;
            child.gameObject.SetActive(false);
        }

        Animator animator = model.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = model.AddComponent<Animator>();

        RuntimeAnimatorController controller =
            Resources.Load<RuntimeAnimatorController>(ControllerResourcePath);
        if (controller != null)
        {
            animator.runtimeAnimatorController = controller;
        }
        else
        {
            Debug.LogWarning(
                "[Mascot] Animator Controller belum dibuat. Buka project di Unity " +
                "sekali supaya MascotControllerBuilder membuatnya, atau pakai menu " +
                "Tools > Mascot > Rebuild Animator Controller.");
        }
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        MascotAnimationController wrapper =
            model.GetComponent<MascotAnimationController>();
        if (wrapper == null)
            wrapper = model.AddComponent<MascotAnimationController>();
        wrapper.Bind(animator);
        wrapper.PlayEntry(mascotRoot.transform, Resources.Load<Texture2D>(TextureResourcePath));

        return wrapper;
    }

    private static void SetLayerRecursively(GameObject obj, int layer)
    {
        if (obj == null) return;
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    // Bubble digambar prosedural oleh MascotBubble sebagai satu
    // bentuk menyatu. Di sini cukup siapkan canvas, tunas sprite di
    // kiri atas, dan posisi teks awal.
    private static void ResizeBubble(GameObject mascotRoot)
    {
        Transform bubbleCanvas = mascotRoot.transform.Find("BubbleCanvas");
        if (bubbleCanvas == null) return;

        bubbleCanvas.localScale = new Vector3(0.0009f, 0.0009f, 0.0009f);

        RectTransform rect = bubbleCanvas as RectTransform;
        if (rect != null)
        {
            rect.sizeDelta = new Vector2(360f, 276f);
            rect.anchoredPosition = new Vector2(0f, 0.5f);
        }

        Image bubbleImage = bubbleCanvas.GetComponentInChildren<Image>(true);
        if (bubbleImage == null) return;
        Transform bubbleRoot = bubbleImage.transform;

        Image sprout = GetOrCreateBubblePart(bubbleRoot, "BubbleSprout", "Mascot/bubble-sprout");
        if (sprout != null)
        {
            RectTransform sproutRect = sprout.rectTransform;
            sproutRect.anchorMin = new Vector2(0f, 1f);
            sproutRect.anchorMax = new Vector2(0f, 1f);
            sproutRect.pivot = new Vector2(0.5f, 0.5f);
            sproutRect.sizeDelta = new Vector2(92f, 50f);
            // Tunas duduk di garis outline atas, tidak masuk area krem.
            sproutRect.anchoredPosition = new Vector2(58f, 18f);
        }

        Transform bubbleText = FindDeep(bubbleCanvas, "BubbleText");
        RectTransform textRect = bubbleText as RectTransform;
        if (textRect != null)
        {
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(32f, 70f);
            textRect.offsetMax = new Vector2(-32f, -16f);
            textRect.SetAsLastSibling();
        }
    }

    private static Sprite LoadSprite(string resourcePath)
    {
        Sprite sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite != null) return sprite;

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            Debug.LogWarning("[Mascot] Aset bubble tidak ditemukan di Resources/" + resourcePath + ".");
            return null;
        }
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            100f);
    }

    private static Image GetOrCreateBubblePart(Transform parent, string partName, string resourcePath)
    {
        Transform existing = parent.Find(partName);
        Image image = existing != null ? existing.GetComponent<Image>() : null;
        if (image == null)
        {
            GameObject part = new GameObject(partName, typeof(RectTransform), typeof(Image));
            part.transform.SetParent(parent, false);
            image = part.GetComponent<Image>();
        }

        Sprite sprite = LoadSprite(resourcePath);
        if (sprite != null)
        {
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
        }
        image.raycastTarget = false;
        return image;
    }

    private static Transform FindDeep(Transform parent, string childName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName) return child;
        }
        return null;
    }

    private static void ApplyAtlasMaterial(GameObject model)
    {
        Texture2D atlas = Resources.Load<Texture2D>(TextureResourcePath);
        if (atlas == null) return;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (shader == null) return;

        var material = new Material(shader) { name = "RakuAtlas" };
        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", atlas);
        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", atlas);
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", Color.white);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", 0.25f);

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            renderer.sharedMaterial = material;
    }

    private static void Normalize(Transform model, Transform root)
    {
        Bounds bounds;
        if (!TryGetLocalBounds(model, root, out bounds) || bounds.size.y <= 0.0001f)
            return;

        float scaleFactor = TargetHeightMeters / bounds.size.y;
        model.localScale = model.localScale * scaleFactor;

        if (!TryGetLocalBounds(model, root, out bounds))
            return;

        Vector3 offset = model.localPosition;
        offset.x -= bounds.center.x;
        offset.y -= bounds.min.y;
        offset.z -= bounds.center.z;
        model.localPosition = offset;
    }

    private static bool TryGetLocalBounds(Transform model, Transform root, out Bounds localBounds)
    {
        localBounds = new Bounds();
        bool hasBounds = false;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Bounds worldBounds = renderer.bounds;
            Vector3 min = worldBounds.min;
            Vector3 max = worldBounds.max;

            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 corner = new Vector3(
                            x == 0 ? min.x : max.x,
                            y == 0 ? min.y : max.y,
                            z == 0 ? min.z : max.z);
                        Vector3 localCorner = root.InverseTransformPoint(corner);

                        if (!hasBounds)
                        {
                            localBounds = new Bounds(localCorner, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localCorner);
                        }
                    }
        }

        return hasBounds;
    }
}