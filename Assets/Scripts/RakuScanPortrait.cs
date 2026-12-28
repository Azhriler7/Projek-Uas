using UnityEngine;
using UnityEngine.UI;

// Potret di Overlay menampilkan model AR yang sama lewat kamera kecil.
// Layer 30 kosong di project, dan dikecualikan dari kamera AR selama Scan.
internal sealed class RakuScanPortrait
{
    private const int PortraitLayer = 30;
    private readonly Camera _arCamera;
    private readonly Camera _camera;
    private readonly RenderTexture _texture;
    private readonly RawImage _image;
    private readonly Transform _pivot;
    private readonly Transform _model;
    private readonly Transform _arParent;
    private readonly Renderer[] _renderers;
    private readonly int[] _layers;
    private int _originalMask;

    public RakuScanPortrait(Camera arCamera, RectTransform slot, Transform model, float scale)
    {
        _arCamera = arCamera;
        _model = model;
        _arParent = model.parent;
        _renderers = model.GetComponentsInChildren<Renderer>(true);
        _layers = new int[_renderers.Length];

        foreach (Transform child in slot) child.gameObject.SetActive(false);
        _texture = new RenderTexture(320, 384, 16, RenderTextureFormat.ARGB32);
        _image = slot.gameObject.AddComponent<RawImage>();
        _image.raycastTarget = false;
        _image.texture = _texture;

        _camera = new GameObject("Raku Portrait Camera").AddComponent<Camera>();
        _camera.enabled = false;
        _camera.orthographic = true;
        // Sisakan ruang di atas tunas untuk puncak lompatan saat scan berhasil.
        _camera.orthographicSize = 0.24f * scale;
        _camera.nearClipPlane = 0.1f;
        _camera.farClipPlane = 3f;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Color.clear;
        _camera.allowHDR = false;
        _camera.allowMSAA = false;
        _camera.cullingMask = 1 << PortraitLayer;
        _camera.targetTexture = _texture;
        _pivot = new GameObject("Raku Portrait").transform;
        _pivot.SetParent(_camera.transform, false);
        _pivot.localPosition = new Vector3(0f, -0.205f * scale, 1.5f);
        _pivot.localRotation = Quaternion.Euler(0f, 180f, 0f);
    }

    public void Show()
    {
        if (_camera.enabled) return;
        _originalMask = _arCamera.cullingMask;
        _arCamera.cullingMask &= ~(1 << PortraitLayer);
        for (int i = 0; i < _renderers.Length; i++)
        {
            _layers[i] = _renderers[i].gameObject.layer;
            _renderers[i].gameObject.layer = PortraitLayer;
        }
        // Pertahankan skala placeholder AR ketika Raku dipindah ke kamera potret.
        _pivot.localScale = _arParent.lossyScale;
        _model.SetParent(_pivot, false);
        _camera.enabled = true;
    }

    public void Hide()
    {
        if (_camera == null || !_camera.enabled) return;
        _camera.enabled = false;
        if (_arCamera != null) _arCamera.cullingMask = _originalMask;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null) _renderers[i].gameObject.layer = _layers[i];
        }
        if (_model != null && _arParent != null) _model.SetParent(_arParent, false);
    }

    public void Dispose()
    {
        Hide();
        if (_camera != null)
        {
            _camera.targetTexture = null;
            Object.Destroy(_camera.gameObject);
        }
        if (_image != null) Object.Destroy(_image);
        Object.Destroy(_texture);
    }
}
