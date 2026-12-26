using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class MascotGestureManipulator : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private Transform targetMascot;
    [SerializeField] private Behaviour idleTurnBehaviour;

    [Header("Drag, Rotate & Scale")]
    [SerializeField] private float dragSensitivity = 0.0005f;
    [SerializeField] private float rotateSpeedDegPerPx = 0.30f;
    [SerializeField] private float minScale = 0.25f;
    [SerializeField] private float maxScale = 2.5f;
    [SerializeField] private float pinchScaleSensitivity = 0.0035f;
    [SerializeField] private bool ignoreWhenPointerOverUi = true;

    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
    private Vector3 _baseScale = Vector3.one;
    private float _scaleFactor = 1f;
    private bool _isDragging;
    private bool _isRotating;
    private bool _isPinching;
    private Vector2 _prevPos0;
    private float _prevPinchDist;
    private float _prevPinchAngle;
    private float _resumeIdleTimer;

    // Lifecycle
    private void Awake()
    {
        ResolveTargets();
        _baseScale = targetMascot != null ? targetMascot.localScale : Vector3.one;
        _scaleFactor = 1f;
    }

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

        var t0 = touch.touches[0];
        var t1 = touch.touches[1];
        bool p0 = t0.press.isPressed;
        bool p1 = t1.press.isPressed;

        if (!p0)
        {
            _isDragging = false;
            _isPinching = false;
            return false;
        }

        Vector2 pos0 = t0.position.ReadValue();
        if (ignoreWhenPointerOverUi && IsPointerOverUi(pos0))
        {
            _isDragging = false;
            _isPinching = false;
            return false;
        }

        // 2 jari: Pinch Scale + Twist Rotate
        if (p1)
        {
            Vector2 pos1 = t1.position.ReadValue();
            float dist = Vector2.Distance(pos0, pos1);
            float angle = Mathf.Atan2(pos1.y - pos0.y, pos1.x - pos0.x) * Mathf.Rad2Deg;

            if (!_isPinching)
            {
                _isPinching = true;
                _isDragging = false;
                _prevPinchDist = Mathf.Max(1f, dist);
                _prevPinchAngle = angle;
                PauseIdleTurn();
            }
            else
            {
                float deltaDist = dist - _prevPinchDist;
                float deltaAngle = Mathf.DeltaAngle(_prevPinchAngle, angle);
                _prevPinchDist = dist;
                _prevPinchAngle = angle;

                ApplyScaleDelta(deltaDist * pinchScaleSensitivity);
                targetMascot.Rotate(Vector3.up, -deltaAngle, Space.World);
                PauseIdleTurn();
            }
            return true;
        }

        // 1 jari: Geser (Drag)
        _isPinching = false;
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

        // Klik kanan: Putar
        if (mouse.rightButton.wasPressedThisFrame && !overUi)
        {
            _isRotating = true;
            _prevPos0 = pos;
            PauseIdleTurn();
        }
        else if (mouse.rightButton.isPressed && _isRotating)
        {
            float dx = pos.x - _prevPos0.x;
            _prevPos0 = pos;
            targetMascot.Rotate(Vector3.up, -dx * rotateSpeedDegPerPx, Space.World);
            PauseIdleTurn();
        }
        else if (!mouse.rightButton.isPressed)
        {
            _isRotating = false;
        }

        // Scroll: Scale
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f && !overUi)
        {
            ApplyScaleDelta(scroll * 0.001f);
            PauseIdleTurn();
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

    private void ApplyScaleDelta(float delta)
    {
        _scaleFactor = Mathf.Clamp(_scaleFactor + delta, minScale, maxScale);
        targetMascot.localScale = _baseScale * _scaleFactor;
    }

    public void ResetTransform()
    {
        _scaleFactor = 1f;
        if (targetMascot != null)
        {
            targetMascot.localScale = _baseScale;
            targetMascot.localRotation = Quaternion.identity;
        }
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