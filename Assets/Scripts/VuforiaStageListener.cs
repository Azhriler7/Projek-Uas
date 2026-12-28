using System.Collections.Generic;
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
    private WasteScanController _controller;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();
    private Vector2 _pressPosition;
    private bool _pendingTap;

    void Awake()
    {
        _controller = FindObjectOfType<WasteScanController>();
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
        _pendingTap = false;
        if (positioningBehaviour != null)
            positioningBehaviour.OnContentPlaced.RemoveListener(HandleContentPlaced);
    }

    void Update()
    {
        if (_planeFinder == null || (_controller != null && !_controller.CanPlaceOnGround))
        {
            _pendingTap = false;
            return;
        }

        var touch = Touchscreen.current;
        if (touch != null)
        {
            var primary = touch.primaryTouch;
            if (touch.touches[1].press.isPressed ||
                primary.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                _pendingTap = false;
                return;
            }
            TrackTap(primary.position.ReadValue(), primary.press.wasPressedThisFrame,
                primary.press.wasReleasedThisFrame);
        }
        else if (Mouse.current != null)
        {
            var mouse = Mouse.current;
            TrackTap(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame,
                mouse.leftButton.wasReleasedThisFrame);
        }
    }

    private void TrackTap(Vector2 position, bool pressed, bool released)
    {
        if (pressed)
        {
            _pressPosition = position;
            _pendingTap = !HitsHud(position);
        }
        if (!_pendingTap) return;

        // Drag, pinch dan tombol HUD tidak boleh memindahkan anchor.
        float tolerance = Mathf.Max(12f, Screen.dpi * 0.08f);
        if ((position - _pressPosition).sqrMagnitude > tolerance * tolerance)
            _pendingTap = false;
        if (!released || !_pendingTap) return;

        _pendingTap = false;
        if (HitsHud(position)) return;
        if (_controller != null && _controller.HandleHeadTap(position)) return;
        _planeFinder.PerformHitTest(position);
    }

    private bool HitsHud(Vector2 position)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;
        _hits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = position }, _hits);
        foreach (RaycastResult hit in _hits)
        {
            if (hit.module is UnityEngine.UI.GraphicRaycaster) return true;
        }
        return false;
    }

    private void HandleContentPlaced(GameObject obj)
    {
        if (_controller != null)
            _controller.OnContentPlaced(obj);
        else if (mascotAnchor != null)
            mascotAnchor.PlaceMascotAtStage();
    }
}
