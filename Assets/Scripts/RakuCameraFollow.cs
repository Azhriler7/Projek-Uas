using UnityEngine;

// Pose tambahan sesudah Animator. Sudut badan disimpan relatif terhadap anchor,
// sehingga langkah tidak menggeser posisi atau mengubah skala AR.
internal sealed class RakuCameraFollow
{
    private const float NeckLimit = 48f;
    private const float StepDuration = 0.44f;
    private readonly Transform _model, _hips, _head, _sprout, _earL, _earR;
    private readonly Leg _left, _right;
    private readonly float _headLength;
    private Camera _camera;
    private float _yaw, _pitch, _body, _stepAngle, _phase;
    private bool _turning, _posed, _legsPosed;
    private Quaternion _hipsRotation;
    private Vector3 _hipsPosition;

    public RakuCameraFollow(Transform model, Transform head, Transform sprout)
    {
        _model = model;
        _head = head;
        _sprout = sprout;
        _headLength = head.InverseTransformPoint(sprout.position).magnitude;
        _earL = head.Find("Ear.L");
        _earR = head.Find("Ear.R");
        for (Transform parent = head.parent; parent != null && parent != model; parent = parent.parent)
        {
            if (parent.name != "Hips") continue;
            _hips = parent;
            break;
        }
        if (_hips == null) return;
        _left = new Leg(_hips.Find("Thigh.L/Shin.L/Foot.L"));
        _right = new Leg(_hips.Find("Thigh.R/Shin.R/Foot.R"));
    }

    public bool Active => _camera != null && _hips != null;

    public void Follow(Camera camera)
    {
        Restore();
        _camera = camera;
        // Saat masuk tanah, pertahankan arah terakhir sampai Raku tersembunyi.
        if (camera != null) _body = 0f;
        _yaw = _pitch = _stepAngle = _phase = 0f;
        _turning = false;
    }

    // Ukuran relatif terhadap jarak Head–Sprout pada rig Raku. Gunakan titik
    // tertinggi di layar, bukan tinggi dunia atau bounds gabungan dengan ekor.
    public Vector3 BubbleScreenPoint(Camera camera)
    {
        Vector3 center = _head.TransformPoint(Vector3.up * (_headLength * 0.5f));
        Vector3 point = camera.WorldToScreenPoint(center);
        float radius = _head.TransformVector(Vector3.up * (_headLength * 0.58f)).magnitude;
        point.y = camera.WorldToScreenPoint(center + camera.transform.up * radius).y;
        IncludeTip(camera, _sprout, new Vector3(-0.16f, 0.30f, 0f), ref point);
        IncludeTip(camera, _sprout, new Vector3(0.16f, 0.27f, 0f), ref point);
        IncludeTip(camera, _earL, new Vector3(-0.17f, 0.40f, 0f), ref point);
        IncludeTip(camera, _earR, new Vector3(0.17f, 0.40f, 0f), ref point);
        return point;
    }

    private void IncludeTip(Camera camera, Transform bone, Vector3 offset, ref Vector3 point)
    {
        if (bone == null) return;
        Vector3 tip = camera.WorldToScreenPoint(bone.TransformPoint(offset * _headLength));
        if (tip.z > 0.01f) point.y = Mathf.Max(point.y, tip.y);
    }

    public void Restore()
    {
        if (!_posed) return;
        _hips.localRotation = _hipsRotation;
        _hips.localPosition = _hipsPosition;
        if (_legsPosed)
        {
            _left.Restore();
            _right.Restore();
        }
        _posed = _legsPosed = false;
    }

    public void ApplyHeading()
    {
        if (_hips == null) return;
        _hipsRotation = _hips.localRotation;
        _hipsPosition = _hips.localPosition;
        _posed = true;
        _hips.Rotate(_model.up, _body, Space.World);
    }

    public void Apply(bool canStep)
    {
        if (!Active) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float size = _head.TransformVector(Vector3.up * _headLength).magnitude;
        Vector3 eyeLevel = _head.position + _model.up * (size * 0.5f);
        Vector3 view = _model.InverseTransformDirection(_camera.transform.position - eyeLevel);
        float flat = new Vector2(view.x, view.z).magnitude;
        // Tepat di atas kepala, yaw kamera tidak stabil.
        float target = flat > size * 0.2f ? Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg : _body + _yaw;
        float delta = Mathf.DeltaAngle(_body, target);
        if (Mathf.Abs(delta) > 165f && Mathf.Abs(_yaw) > 15f)
            delta = Mathf.Sign(_yaw) * Mathf.Abs(delta);

        float response = 1f - Mathf.Exp(-13f * dt);
        _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(delta, -NeckLimit, NeckLimit), response);
        float pitch = -Mathf.Atan2(view.y, flat) * Mathf.Rad2Deg;
        _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(pitch, -45f, 32f), response);

        // Kepala mendahului badan. Selesaikan sepasang langkah sebelum
        // memutuskan arah berikutnya agar jitter tracking tidak memicu putaran.
        if (canStep && _stepAngle == 0f)
        {
            if (Mathf.Abs(delta) > NeckLimit && Mathf.Abs(_yaw) > NeckLimit - 3f &&
                Mathf.Sign(delta) == Mathf.Sign(_yaw)) _turning = true;
            if (Mathf.Abs(delta) < 22f || Mathf.Sign(_yaw) != Mathf.Sign(delta)) _turning = false;
            if (_turning)
            {
                _phase = 0f;
                _stepAngle = Mathf.Clamp(delta * 0.84f, -38f, 38f);
            }
        }

        if (!canStep)
        {
            _stepAngle = 0f;
            _turning = false;
        }
        if (_stepAngle != 0f)
        {
            float previous = Mathf.SmoothStep(0f, 1f, _phase);
            _phase = Mathf.Min(1f, _phase + dt / StepDuration);
            float advance = _stepAngle * (Mathf.SmoothStep(0f, 1f, _phase) - previous);
            _body = Mathf.DeltaAngle(0f, _body + advance);
            _yaw = Mathf.Clamp(_yaw - advance, -NeckLimit, NeckLimit);
            if (_phase >= 1f) _stepAngle = 0f;
        }

        ApplyHeading();
        if (_stepAngle != 0f && _left.Valid && _right.Valid) Step(size);

        // Pertahankan kemiringan ekspresif klip, redam arah pandang bawaannya.
        Quaternion body = _model.rotation * Quaternion.Euler(0f, _body, 0f);
        Quaternion animated = Quaternion.Inverse(body) * _head.rotation;
        Quaternion correction = Quaternion.FromToRotation(animated * Vector3.forward, Vector3.forward);
        _head.rotation = body * Quaternion.Euler(_pitch, _yaw, 0f)
            * Quaternion.Slerp(Quaternion.identity, correction, 0.8f) * animated;
    }

    private void Step(float size)
    {
        _legsPosed = true;
        float bodyPhase = Mathf.SmoothStep(0f, 1f, _phase);
        float lead = Mathf.Clamp01(_phase * 2f);
        float trail = Mathf.Clamp01(_phase * 2f - 1f);
        float wave = Mathf.Sin(_phase * Mathf.PI * 2f);
        Vector3 axis = _model.up;
        Vector3 pivot = _hips.position;
        Vector3 right = Quaternion.AngleAxis(_body, axis) * _model.right;
        _left.Target(pivot, axis, _stepAngle > 0f ? trail : lead, bodyPhase, _stepAngle, size);
        _right.Target(pivot, axis, _stepAngle > 0f ? lead : trail, bodyPhase, _stepAngle, size);
        _hips.position -= size * (right * (Mathf.Sign(_stepAngle) * wave * 0.032f)
            + axis * (0.025f * Mathf.Sin(_phase * Mathf.PI)));
        Vector3 forward = Vector3.Cross(right, axis);
        _left.Bend(forward);
        _right.Bend(forward);
    }

    // IK dua ruas untuk rig Generic. Kaki penopang mengimbangi rotasi pinggul,
    // sedangkan kaki yang melangkah mengikuti busur pendek dan mendarat perlahan.
    private sealed class Leg
    {
        private readonly Transform _thigh, _shin, _foot;
        private Quaternion _upper, _lower, _ankle, _landing;
        private Vector3 _destination;
        public bool Valid => _foot != null;

        public Leg(Transform foot)
        {
            _foot = foot;
            if (foot == null) return;
            _shin = foot.parent;
            _thigh = _shin.parent;
        }

        public void Restore()
        {
            _thigh.localRotation = _upper;
            _shin.localRotation = _lower;
            _foot.localRotation = _ankle;
        }

        public void Target(Vector3 pivot, Vector3 up, float t, float body, float angle, float size)
        {
            _upper = _thigh.localRotation;
            _lower = _shin.localRotation;
            _ankle = _foot.localRotation;
            Quaternion arc = Quaternion.AngleAxis((Mathf.SmoothStep(0f, 1f, t) - body) * angle, up);
            float lift = Mathf.Sin(t * Mathf.PI);
            _destination = pivot + arc * (_foot.position - pivot) + up * (0.085f * size * lift * lift);
            _landing = arc * _foot.rotation;
        }

        public void Bend(Vector3 forward)
        {
            Vector3 origin = _thigh.position;
            float upper = Vector3.Distance(origin, _shin.position);
            float lower = Vector3.Distance(_shin.position, _foot.position);
            Vector3 direction = (_destination - origin).normalized;
            float reach = Mathf.Clamp(Vector3.Distance(origin, _destination),
                Mathf.Abs(upper - lower) + 0.00001f, upper + lower);
            float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
            Vector3 bend = Vector3.ProjectOnPlane(forward, direction).normalized;
            Vector3 knee = direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            _thigh.rotation = Quaternion.FromToRotation(_shin.position - origin, knee) * _thigh.rotation;
            _shin.rotation = Quaternion.FromToRotation(_foot.position - _shin.position, _destination - _shin.position) * _shin.rotation;
            _foot.rotation = _landing;
        }
    }
}
