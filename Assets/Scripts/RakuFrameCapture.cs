using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

// Hanya kamera AR. HUD Overlay dan potret Raku dirender terpisah.
internal static class RakuFrameCapture
{
    public static Task<byte[]> Capture(Camera camera, int maxDimension, int quality)
    {
        if (camera == null) return Task.FromResult<byte[]>(null);
        float scale = Mathf.Min(1f, Mathf.Clamp(maxDimension, 64, 1024) / (float)Mathf.Max(1, Screen.width, Screen.height));
        int width = Mathf.Max(1, Mathf.RoundToInt(Screen.width * scale));
        int height = Mathf.Max(1, Mathf.RoundToInt(Screen.height * scale));
        RenderTexture oldActive = RenderTexture.active;
        RenderTexture oldTarget = camera.targetTexture;
        RenderTexture frame = null;
        bool pending = false;
        try
        {
            frame = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = frame;
            camera.Render();
            if (!SystemInfo.supportsAsyncGPUReadback)
                return Encode(ReadPixels(frame), width, height, quality);

            var completion = new TaskCompletionSource<byte[]>();
            AsyncGPUReadback.Request(frame, 0, TextureFormat.RGBA32, request =>
            {
                // Callback tetap memiliki frame jika pengguna keluar saat permintaan berjalan.
                try
                {
                    byte[] pixels = request.hasError ? ReadPixels(frame) : request.GetData<byte>().ToArray();
                    Encode(pixels, width, height, quality).ContinueWith(task =>
                        completion.TrySetResult(task.Status == TaskStatus.RanToCompletion ? task.Result : null));
                }
                catch (Exception) { completion.TrySetResult(null); }
                finally { RenderTexture.ReleaseTemporary(frame); }
            });
            pending = true;
            return completion.Task;
        }
        catch (Exception)
        {
            Debug.LogWarning("[Raku] Gagal mengambil frame kamera.");
            return Task.FromResult<byte[]>(null);
        }
        finally
        {
            camera.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            if (!pending && frame != null) RenderTexture.ReleaseTemporary(frame);
        }
    }

    private static byte[] ReadPixels(RenderTexture frame)
    {
        RenderTexture oldActive = RenderTexture.active;
        var texture = new Texture2D(frame.width, frame.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = frame;
            texture.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
            return texture.GetRawTextureData();
        }
        finally
        {
            RenderTexture.active = oldActive;
            UnityEngine.Object.Destroy(texture);
        }
    }

    private static Task<byte[]> Encode(byte[] pixels, int width, int height, int quality) =>
        Task.Run(() => ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_UNorm,
            (uint)width, (uint)height, 0, quality));
}
