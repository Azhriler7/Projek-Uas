using UnityEngine;

public class CameraFallbackSpawner : MonoBehaviour
{
    [SerializeField] private Camera arCamera;
    [SerializeField] private GameObject mascotPrefab;
    [SerializeField] private float distance = 1.6f;

    private GameObject _current;
    public MascotBubble CurrentBubble { get; private set; }

    public void SpawnInFrontOfCamera()
    {
        if (arCamera == null) arCamera = Camera.main;
        if (arCamera == null || mascotPrefab == null) return;

        Vector3 targetPos = arCamera.transform.position + arCamera.transform.forward * distance;
        targetPos.y -= 0.25f;

        if (_current == null)
        {
            _current = Instantiate(mascotPrefab, targetPos, Quaternion.identity);
            CurrentBubble = _current.GetComponentInChildren<MascotBubble>();
        }
        else
        {
            _current.transform.position = targetPos;
        }

        if (CurrentBubble != null)
            CurrentBubble.ShowMessage("Halo! Mau tanya apa?");
    }
}