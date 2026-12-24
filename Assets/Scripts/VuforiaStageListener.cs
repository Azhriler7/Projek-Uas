using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Vuforia;

// Menangani tap Ground Plane sendiri.
//
// AnchorInputListenerBehaviour bawaan Vuforia melempar
// NullReferenceException tiap frame di Android saat project memakai
// Input System package saja, karena ia membaca mouse yang tidak ada
// di HP. Komponen itu dimatikan saat runtime dan tap sentuh diteruskan
// langsung ke PlaneFinderBehaviour.PerformHitTest.
public class VuforiaStageListener : MonoBehaviour
{
    [SerializeField] private ContentPositioningBehaviour positioningBehaviour;
    [SerializeField] private VuforiaMascotAnchor mascotAnchor;

    private PlaneFinderBehaviour _planeFinder;
    private float _lastTapTime = -10f;

    void Awake()
    {
        _planeFinder = FindObjectOfType<PlaneFinderBehaviour>();

        AnchorInputListenerBehaviour vuforiaInput =
            FindObjectOfType<AnchorInputListenerBehaviour>();
        if (vuforiaInput != null)
            vuforiaInput.enabled = false;
    }

    void OnEnable()
    {
        if (positioningBehaviour != null)
            positioningBehaviour.OnContentPlaced.AddListener(HandleContentPlaced);
    }

    void OnDisable()
    {
        if (positioningBehaviour != null)
            positioningBehaviour.OnContentPlaced.RemoveListener(HandleContentPlaced);
    }

    void Update()
    {
        if (_planeFinder == null) return;
        if (Time.time - _lastTapTime < 0.35f) return;

        Vector2 screenPosition;
        int pointerId;
        if (!TryGetTap(out screenPosition, out pointerId)) return;

        // Tap di tombol atau kolom chat bukan tap Ground Plane.
        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject(pointerId))
            return;

        _lastTapTime = Time.time;
        _planeFinder.PerformHitTest(screenPosition);
    }

    private static bool TryGetTap(out Vector2 screenPosition, out int pointerId)
    {
        screenPosition = Vector2.zero;
        pointerId = -1;

        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null &&
            touchscreen.primaryTouch.press.wasPressedThisFrame)
        {
            screenPosition = touchscreen.primaryTouch.position.ReadValue();
            pointerId = touchscreen.primaryTouch.touchId.ReadValue();
            return true;
        }

        // Cadangan untuk tes di Editor dengan mouse.
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            screenPosition = mouse.position.ReadValue();
            pointerId = -1;
            return true;
        }

        return false;
    }

    private void HandleContentPlaced(GameObject obj)
    {
        if (mascotAnchor != null)
            mascotAnchor.PlaceMascotAtStage();
    }
}
