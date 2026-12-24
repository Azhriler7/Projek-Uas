using UnityEngine;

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

    public static MascotAnimationController Attach(GameObject mascotRoot)
    {
        if (mascotRoot == null) return null;

        Transform existing = mascotRoot.transform.Find(ModelRootName);
        if (existing != null)
            return existing.GetComponent<MascotAnimationController>();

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

        ApplyAtlasMaterial(model);
        Normalize(model.transform, mascotRoot.transform);

        // Model berhasil dipasang, kubus placeholder boleh disembunyikan.
        Transform placeholderCube = mascotRoot.transform.Find("Cube");
        if (placeholderCube != null)
            placeholderCube.gameObject.SetActive(false);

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

        return wrapper;
    }

    // Atlas tekstur Raku dipasang sebagai Base Map material URP Unlit.
    // Atlasnya sudah punya shading bawaan, sedangkan normal FBX ini
    // menghadap ke dalam di Unity sehingga material Lit membuatnya
    // jadi siluet hitam (sudah dites di Unity 6). Unlit membuat Raku
    // terbaca jelas di AR dan konsisten di Unity 2022 maupun 6.
    // Dibuat saat runtime supaya tidak perlu file .mat hasil Unity 6.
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

    // Tinggi model sumber sekitar 1,15 meter. Normalisasi di sini membuat
    // Raku tampil sekitar 33 cm di AR, kaki di titik root, sama di
    // Unity 2022 dan Unity 6.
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
