using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Profil sementara untuk scene AR Android. Jangan simpan perubahan ke aset URP di Editor.
internal sealed class RakuArPerformance
{
    private readonly Camera _camera;
    private readonly UniversalRenderPipelineAsset _pipeline;
    private readonly int _fps;
    private readonly float _scale;
    private readonly bool _hdr, _msaa;

    public RakuArPerformance(Camera camera)
    {
        _camera = camera;
        _fps = Application.targetFrameRate;
        Application.targetFrameRate = 30;
        if (_camera != null)
        {
            _hdr = camera.allowHDR;
            _msaa = camera.allowMSAA;
            camera.allowHDR = false;
            camera.allowMSAA = false;
        }
        _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (_pipeline != null)
        {
            _scale = _pipeline.renderScale;
            _pipeline.renderScale = Mathf.Min(_scale, 0.85f);
        }
    }

    public void Restore()
    {
        Application.targetFrameRate = _fps;
        if (_pipeline != null) _pipeline.renderScale = _scale;
        if (_camera == null) return;
        _camera.allowHDR = _hdr;
        _camera.allowMSAA = _msaa;
    }
}
