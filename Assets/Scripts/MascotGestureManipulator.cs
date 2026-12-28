using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class MascotGestureManipulator : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private Transform targetMascot;
    [SerializeField] private Behaviour idleTurnBehaviour;

    [Header("Drag")]
    [SerializeField] private float dragSensitivity = 0.0005f;
    [SerializeField] private bool ignoreWhenPointerOverUi = true;

    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
    private bool _isDragging;
    private Vector2 _prevPos0;
    private float _resumeIdleTimer;

    // Lifecycle
    private void OnEnable()
    {
        ResolveTargets();
    }

    private void Update()
    {
        if (targetMascot == null) return;
        UpdateResumeIdle();
        if (TryHandleTouch()) return;
        HandleMouseEditorFallback();
    }

    // TargetResolution
    private void ResolveTargets()
    {
        if (targetMascot == null)
        {
            targetMascot = transform.childCount > 0 ? transform.GetChild(0) : transform;
        }
        if (idleTurnBehaviour == null && targetMascot != null)
        {
            idleTurnBehaviour = targetMascot.GetComponent<MascotIdleMotion>()
                ?? (Behaviour)targetMascot.GetComponent("FaceCamera");
        }
    }

    // TouchInput
    private bool TryHandleTouch()
    {
        var touch = Touchscreen.current;
        if (touch == null) return false;

        // Ukuran AR tetap. Jangan ubah posisi atau orientasi saat mencubit layar.
        var t0 = touch.touches[0];
        for (int i = 1; i < touch.touches.Count; i++)
        {
            if (!touch.touches[i].press.isPressed) continue;
            _isDragging = false;
            return true;
        }
        if (!t0.press.isPressed)
        {
            _isDragging = false;
            return false;
        }
        Vector2 pos0 = t0.position.ReadValue();
        if (ignoreWhenPointerOverUi && IsPointerOverUi(pos0))
        {
            _isDragging = false;
            return true;
        }

        if (!_isDragging)
        {
            _isDragging = true;
            _prevPos0 = pos0;
            PauseIdleTurn();
        }
        else
        {
            Vector2 delta = pos0 - _prevPos0;
            _prevPos0 = pos0;
            ApplyDragDelta(delta);
            PauseIdleTurn();
        }
        return true;
    }

    // EditorFallback
    private void HandleMouseEditorFallback()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 pos = mouse.position.ReadValue();
        bool overUi = ignoreWhenPointerOverUi && IsPointerOverUi(pos);

        // Klik kiri: Geser
        if (mouse.leftButton.wasPressedThisFrame && !overUi)
        {
            _isDragging = true;
            _prevPos0 = pos;
            PauseIdleTurn();
        }
        else if (mouse.leftButton.isPressed && _isDragging)
        {
            Vector2 delta = pos - _prevPos0;
            _prevPos0 = pos;
            ApplyDragDelta(delta);
            PauseIdleTurn();
        }
        else if (!mouse.leftButton.isPressed)
        {
            _isDragging = false;
        }
    }

    // TransformHelpers
    private void ApplyDragDelta(Vector2 screenDelta)
    {
        Camera cam = Camera.main ?? FindObjectOfType<Camera>();
        if (cam == null) return;

        Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
        Vector3 up = Vector3.up;
        Vector3 move = (right * screenDelta.x + up * screenDelta.y) * dragSensitivity;
        transform.position += move;
    }

    public void ResetTransform()
    {
        _isDragging = false;
        if (targetMascot != null) targetMascot.localRotation = Quaternion.identity;
    }

    private void PauseIdleTurn()
    {
        _resumeIdleTimer = 1.5f;
        if (idleTurnBehaviour != null) idleTurnBehaviour.enabled = false;
    }

    private void UpdateResumeIdle()
    {
        if (_resumeIdleTimer <= 0f) return;
        _resumeIdleTimer -= Time.unscaledDeltaTime;
        if (_resumeIdleTimer <= 0f && idleTurnBehaviour != null)
            idleTurnBehaviour.enabled = true;
    }

    private bool IsPointerOverUi(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;
        PointerEventData ped = new PointerEventData(EventSystem.current) { position = screenPos };
        _uiHits.Clear();
        EventSystem.current.RaycastAll(ped, _uiHits);
        return _uiHits.Count > 0;
    }
}
