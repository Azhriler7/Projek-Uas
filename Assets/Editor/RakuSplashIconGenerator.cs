using System.IO;
using UnityEditor;
using UnityEngine;

public static class RakuSplashIconGenerator
{
    private const string OutputPath = "Assets/Art/SplashMascot.png";
    private const string ModelResourcePath = "Mascot/raku";
    private const string TextureResourcePath = "Mascot/raku";
    private const int Resolution = 1024;
    private const int PreviewLayer = 31;

    [MenuItem("Tools/Mascot/Generate SplashMascot.png")]
    public static void GenerateSplashPng()
    {
        GameObject modelPrefab = Resources.Load<GameObject>(ModelResourcePath);
        Texture2D atlas = Resources.Load<Texture2D>(TextureResourcePath);
        if (modelPrefab == null || atlas == null)
        {
            Debug.LogError("[RakuSplashIconGenerator] Model atau tekstur Raku tidak ditemukan di Assets/Resources/Mascot/.");
            return;
        }

        GameObject root = new GameObject("_TempRakuRenderRoot");
        GameObject camObj = new GameObject("_TempRakuRenderCam");
        Material mat = null;
        RenderTexture rt = null;
        Texture2D tex = null;

        try
        {
            root.transform.position = new Vector3(0f, -1000f, 0f);
            GameObject model = Object.Instantiate(modelPrefab, root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            mat = new Material(shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", atlas);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", atlas);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
            bool hasBounds = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }

            SetLayerRecursively(root, PreviewLayer);

            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << PreviewLayer;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.18f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            // Model Raku menghadap +Z, jadi kamera ditaruh di +Z menghadap ke center model
            cam.transform.position = bounds.center + new Vector3(0f, 0f, bounds.size.z + 3f);
            cam.transform.LookAt(bounds.center, Vector3.up);

            rt = new RenderTexture(Resolution, Resolution, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            string dir = Path.GetDirectoryName(OutputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllBytes(OutputPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(OutputPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            Debug.Log("[RakuSplashIconGenerator] Berhasil membuat " + OutputPath);
        }
        finally
        {
            if (rt != null) rt.Release();
            if (tex != null) Object.DestroyImmediate(tex);
            if (mat != null) Object.DestroyImmediate(mat);
            Object.DestroyImmediate(camObj);
            Object.DestroyImmediate(root);
        }
    }

    private static void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}