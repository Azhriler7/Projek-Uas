using UnityEngine;

public class CameraFallbackSpawner : MonoBehaviour
{
    [SerializeField] private Camera arCamera;
    [SerializeField] private GameObject mascotPrefab;
    [SerializeField] private float distance = 1.6f;

    private GameObject _current;
    public MascotBubble CurrentBubble { get; private set; }
    public MascotAnimationController CurrentAnimator { get; private set; }

    public void SpawnInFrontOfCamera()
    {
        var controller = FindObjectOfType<WasteScanController>();
        if (controller != null)
        {
            controller.SpawnInFrontOfCamera();
            return;
        }

        if (arCamera == null) arCamera = Camera.main;
        if (arCamera == null || mascotPrefab == null) return;

        Vector3 targetPos = arCamera.transform.position + arCamera.transform.forward * distance;
        targetPos.y -= 0.25f;

        // Satu Raku bersama untuk semua jalur spawn. Kalau Raku sudah
        // muncul lewat Ground Plane, tombol ini memindahkannya, bukan
        // membuat Raku kedua.
        _current = MascotModelAttacher.GetOrCreateMascot(mascotPrefab);
        if (_current == null) return;

        _current.transform.SetParent(null, true);
        _current.transform.position = targetPos;
        _current.transform.rotation =
            MascotModelAttacher.FaceCameraRotation(arCamera, targetPos);

        CurrentBubble = _current.GetComponentInChildren<MascotBubble>();
        CurrentAnimator = MascotModelAttacher.Attach(_current);

        CurrentAnimator?.FollowCamera(arCamera);
        const string greeting = "Halo! Aku Raku. Mau tanya apa?";
        if (CurrentAnimator != null)
            CurrentAnimator.Greet(CurrentBubble, greeting, 1.8f);
        else if (CurrentBubble != null)
            CurrentBubble.ShowMessage(greeting);
    }
}
