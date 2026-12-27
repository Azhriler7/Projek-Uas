using System.Collections;
using UnityEngine;

// Wrapper tipis di atas Animator Raku (rig Generic hasil Rigify).
// Klip yang tersedia dari paket model: Idle, Wave, Talk, Walk, Run, Jump.
// Animator Controller-nya dibuat oleh MascotControllerBuilder di editor,
// supaya file controller hasil Unity 6 tidak perlu dipush ke repo 2022.
public class MascotAnimationController : MonoBehaviour
{
    public enum State { Idle, Listen, Talk, Wave, Walk, Run, Jump }

    public State CurrentState { get; private set; } = State.Idle;

    private Animator _animator;
    private Coroutine _talkRoutine;
    private Coroutine _greeting;
    private Transform _head, _sprout;
    private Quaternion _headBase, _sproutBase;
    private float _attention;
    private bool _posed;
    private Camera _lookAt;
    private System.Action _onHidden;
    private float _exitDeadline;
    private bool _soilPlayed;
    public RakuFeedback Effects { get; set; }
    public bool Busy => _entryMaterial != null || _talkRoutine != null || _greeting != null || CurrentState != State.Idle;
    private static readonly int BurrowState = Animator.StringToHash("Base Layer.Burrow");
    private Renderer[] _entryRenderers;
    private Material[] _normalMaterials;
    private bool[] _normalUpdateWhenOffscreen;
    private AnimatorCullingMode _normalCulling;
    private Material _entryMaterial;
    private Vector3 _restPosition;
    private float _normalSpeed;
    private bool _entryReady;
    private Coroutine _entryStartRoutine;
    [SerializeField, Min(0f)] private float entryStartDelay = 0.3f;
    private Transform _ground;
    private static readonly int EntryState = Animator.StringToHash("Base Layer.Entry");
    private static readonly int GroundPlane = Shader.PropertyToID("_GroundPlane");

    public void PlayEntry(Transform ground, Texture2D atlas)
    {
        if (!BeginGroundMotion(ground, atlas, EntryState, 0f)) return;
        MascotBubble bubble = ground.GetComponentInChildren<MascotBubble>();
        if (bubble != null) bubble.Hide();
        if (!_entryReady)
            _entryStartRoutine = StartCoroutine(StartFirstEntry());
        else if (Effects != null) Effects.Soil();
    }

    private IEnumerator StartFirstEntry()
    {
        // Beri waktu untuk render awal. Spawn berikutnya bisa langsung bergerak.
        for (int i = 0; i < 5; i++) yield return null;
        if (entryStartDelay > 0f) yield return new WaitForSeconds(entryStartDelay);
        _entryStartRoutine = null;
        _entryReady = true;
        _animator.speed = _normalSpeed;
        if (Effects != null) Effects.Soil();
    }

    public bool TryBurrow(Transform ground, Texture2D atlas, System.Action hidden)
    {
        if (_onHidden != null || _animator == null || !_animator.isActiveAndEnabled) return false;
        // Saat masih di frame awal, pemanggil bisa langsung menyembunyikan Raku.
        if (_entryStartRoutine != null) return false;
        // Membalik Entry yang masih berjalan dari posisi saat ini.
        float progress = _entryMaterial != null
            ? Mathf.Clamp01(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime) : 1f;
        ResetPresentation();
        if (!BeginGroundMotion(ground, atlas, BurrowState, 1f - progress)) return false;
        _onHidden = hidden;
        _exitDeadline = Time.unscaledTime + 3f;
        _soilPlayed = false;
        return true;
    }

    private bool BeginGroundMotion(Transform ground, Texture2D atlas, int state, float start)
    {
        if (_animator == null || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null ||
            !_animator.HasState(0, state) || atlas == null || ground == null) return false;
        if (_entryMaterial != null) return false;

        // Jangan ubah material di Resources. Bidang potong mengikuti posisi tiap Raku.
        Material template = Resources.Load<Material>("Mascot/RakuEntryMat");
        if (template != null && template.shader != null && template.shader.isSupported &&
            template.HasProperty(GroundPlane))
            _entryMaterial = new Material(template);
        else
        {
            Shader shader = Resources.Load<Shader>("Mascot/RakuEntry");
            if (shader == null || !shader.isSupported) return false;
            _entryMaterial = new Material(shader);
        }

        _ground = ground;
        _entryMaterial.SetTexture("_BaseMap", atlas);
        _entryRenderers = GetComponentsInChildren<Renderer>(true);
        _normalMaterials = new Material[_entryRenderers.Length];
        _normalUpdateWhenOffscreen = new bool[_entryRenderers.Length];
        for (int i = 0; i < _entryRenderers.Length; i++)
        {
            Renderer renderer = _entryRenderers[i];
            _normalMaterials[i] = renderer.sharedMaterial;
            renderer.sharedMaterial = _entryMaterial;
            if (renderer is SkinnedMeshRenderer skin)
            {
                _normalUpdateWhenOffscreen[i] = skin.updateWhenOffscreen;
                skin.updateWhenOffscreen = true;
            }
        }
        // Saat Raku tertutup tanah, culling dapat menghentikan pembaruan tulang
        // meski waktu klip terus berjalan. Batasi pengecualian ini ke Entry dan Burrow.
        _restPosition = transform.localPosition;
        _normalSpeed = _animator.speed;
        _normalCulling = _animator.cullingMode;
        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _animator.applyRootMotion = true;
        ClearTriggers();
        if (state == EntryState && !_entryReady) _animator.speed = 0f;
        _animator.Play(state, 0, start);
        _animator.Update(0f);
        UpdateGroundPlane();
        return true;
    }

    private void LateUpdate()
    {
        if (_entryMaterial == null)
        {
            PoseAttention();
            return;
        }
        AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
        if (_onHidden != null)
        {
            if (!_soilPlayed && info.normalizedTime >= 0.36f)
            {
                _soilPlayed = true;
                if (Effects != null) Effects.Soil();
            }
            if (info.fullPathHash != BurrowState || info.normalizedTime >= 1f || Time.unscaledTime >= _exitDeadline)
            {
                var hidden = _onHidden;
                _onHidden = null;
                FinishEntry();
                hidden();
                return;
            }
        }
        else if (info.fullPathHash != EntryState)
        {
            FinishEntry();
            // Jangan batalkan jawaban yang sudah antre saat Entry selesai.
            if (CurrentState != State.Idle) ApplyAnimatorState(CurrentState);
            return;
        }
        UpdateGroundPlane();
    }

    private void UpdateGroundPlane()
    {
        Vector3 normal = _ground.up;
        _entryMaterial.SetVector(GroundPlane,
            new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, _ground.position)));
    }

    private void FinishEntry()
    {
        if (_entryStartRoutine != null)
        {
            StopCoroutine(_entryStartRoutine);
            _entryStartRoutine = null;
        }
        if (_entryMaterial == null) return;
        for (int i = 0; i < _entryRenderers.Length; i++)
        {
            Renderer renderer = _entryRenderers[i];
            if (renderer == null) continue;
            renderer.sharedMaterial = _normalMaterials[i];
            if (renderer is SkinnedMeshRenderer skin)
                skin.updateWhenOffscreen = _normalUpdateWhenOffscreen[i];
        }
        Destroy(_entryMaterial);
        _entryMaterial = null;
        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            _animator.speed = _normalSpeed;
            _animator.cullingMode = _normalCulling;
        }
        transform.localPosition = _restPosition;
    }

    public void ResetPresentation()
    {
        StopAllCoroutines();
        _onHidden = null;
        _lookAt = null;
        _attention = 0f;
        RestorePose();
        _greeting = null;
        _talkRoutine = null;
        FinishEntry();
        CurrentState = State.Idle;
        if (_animator == null || !_animator.isActiveAndEnabled ||
            _animator.runtimeAnimatorController == null) return;

        _animator.Rebind();
        _animator.Update(0f);
    }

    private void OnDisable()
    {
        // Misalnya tab beranda ditutup ketika Entry masih menunggu render.
        if (_entryMaterial != null && _onHidden == null) ResetPresentation();
    }

    private void OnDestroy()
    {
        FinishEntry();
    }

    public void Greet(MascotBubble bubble, string message, float seconds)
    {
        if (_onHidden != null) return;
        CancelActions();
        _greeting = StartCoroutine(GreetAfterEntry(bubble, message, seconds));
    }

    private IEnumerator GreetAfterEntry(MascotBubble bubble, string message, float seconds)
    {
        while (_entryMaterial != null) yield return null;
        if (bubble != null) bubble.ShowMessage(message);
        if (Effects != null) Effects.Bubble();
        SetState(State.Wave);
        yield return new WaitForSeconds(Mathf.Max(2.2f, seconds));
        CurrentState = State.Idle;
        _greeting = null;
    }

    private void CancelActions()
    {
        if (_greeting != null) StopCoroutine(_greeting);
        if (_talkRoutine != null) StopCoroutine(_talkRoutine);
        _greeting = null;
        _talkRoutine = null;
    }

    public Vector3 AboveSprout(Vector3 restingPosition)
    {
        if (_head == null || _sprout == null) return restingPosition;
        Vector3 tip = Vector3.LerpUnclamped(_head.position, _sprout.position, 1.32f);
        float rise = Vector3.Dot(tip - restingPosition, transform.up);
        return restingPosition + transform.up * Mathf.Max(0f, rise);
    }

    public bool HandleHeadTap(Camera cam, Vector2 screen)
    {
        if (cam == null || _head == null || _sprout == null) return false;
        Vector3 chin = cam.WorldToScreenPoint(_head.position);
        Vector3 top = cam.WorldToScreenPoint(_sprout.position);
        if (chin.z <= 0 || top.z <= 0) return false;
        Vector2 center = Vector2.Lerp(chin, top, 0.55f);
        float radius = Mathf.Max(Screen.width * 0.04f, Vector2.Distance(chin, top) * 0.83f);
        if ((screen - center).sqrMagnitude > radius * radius) return false;
        // Tetap konsumsi tap saat sibuk agar anchor tidak berpindah.
        if (!Busy) Greet(null, null, 2.2f);
        return true;
    }

    public void LookAtUser(Camera camera)
    {
        _lookAt = camera;
    }

    private void Update() => RestorePose();

    // Pulihkan pose sebelum Animator mengevaluasi frame berikutnya, termasuk
    // saat culling aktif dan Animator melewatkan pembaruan transform.
    private void RestorePose()
    {
        if (!_posed) return;
        _head.localRotation = _headBase;
        _sprout.localRotation = _sproutBase;
        _posed = false;
    }

    private void PoseAttention()
    {
        if (_head == null || _sprout == null) return;
        bool listening = CurrentState == State.Listen;
        bool typing = _lookAt != null && CurrentState == State.Idle;
        _attention = Mathf.MoveTowards(_attention, listening || typing ? 1f : 0f, Time.deltaTime * 5f);
        if (_attention <= 0f) return;

        _headBase = _head.localRotation;
        _sproutBase = _sprout.localRotation;
        _posed = true;
        Vector3 local = _lookAt != null ? transform.InverseTransformDirection(_lookAt.transform.position - _head.position) : Vector3.forward;
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -22f, 22f);
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, local.magnitude) * Mathf.Rad2Deg, -12f, 10f);
        float tilt = listening ? 9f + 3f * Mathf.Sin(Time.time * 3f) : 0f;
        _head.Rotate(transform.up, yaw * _attention, Space.World);
        _head.Rotate(transform.right, pitch * _attention, Space.World);
        _head.Rotate(transform.forward, tilt * _attention, Space.World);
        _sprout.Rotate(transform.forward, Mathf.Sin(Time.time * 8f) * _attention * 10f, Space.World);
    }

    // Durasi satu klip Talk dari paket model, sekitar 3,4 detik.
    private const float TalkClipSeconds = 3.4f;

    public void Bind(Animator animator)
    {
        _animator = animator;
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
        {
            if (bone.name == "Head") _head = bone;
            if (bone.name == "Sprout") _sprout = bone;
        }
        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            if (_animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null)
                _animator.SetFloat("Speed", 0f);
        }
    }

    public void SetState(State state)
    {
        if (_onHidden != null) return;
        if (state == State.Listen) CancelActions();
        CurrentState = state;
        if (_entryMaterial == null) ApplyAnimatorState(state);
    }

    private void ClearTriggers()
    {
        _animator.ResetTrigger("Idle");
        _animator.ResetTrigger("Wave");
        _animator.ResetTrigger("Talk");
        _animator.ResetTrigger("Jump");
    }

    private void ApplyAnimatorState(State state)
    {
        if (_animator == null || _animator.runtimeAnimatorController == null) return;

        ClearTriggers();
        switch (state)
        {
            case State.Idle:
            case State.Listen:
                // Belum ada klip Listen khusus, Idle dipakai saat menunggu.
                _animator.SetFloat("Speed", 0f);
                _animator.SetTrigger("Idle");
                break;
            case State.Talk:
                _animator.SetTrigger("Talk");
                break;
            case State.Wave:
                _animator.SetTrigger("Wave");
                break;
            case State.Jump:
                _animator.SetTrigger("Jump");
                break;
            case State.Walk:
                _animator.SetFloat("Speed", 1f);
                break;
            case State.Run:
                _animator.SetFloat("Speed", 2f);
                break;
        }
    }

    public void SetSpeed(float speed)
    {
        if (_animator != null)
            _animator.SetFloat("Speed", speed);
    }

    // Bicara selama durasi bubble jawaban tampil. Klip Talk diulang
    // kalau jawabannya lebih panjang dari satu klip, lalu balik ke Idle.
    public void TalkFor(float seconds, bool celebrate = false, bool earned = false)
    {
        if (_onHidden != null) return;
        CancelActions();
        _talkRoutine = StartCoroutine(TalkRoutine(seconds, celebrate, earned));
    }

    private IEnumerator TalkRoutine(float seconds, bool celebrate, bool earned)
    {
        while (_entryMaterial != null) yield return null;
        if (celebrate)
        {
            SetState(State.Jump);
            if (Effects != null) Effects.Success(earned);
            yield return new WaitForSeconds(1.6f);
        }
        else if (Effects != null) Effects.Bubble();
        float remaining = Mathf.Max(0.1f, seconds);
        while (remaining > 0f)
        {
            SetState(State.Talk);
            float wait = Mathf.Min(TalkClipSeconds, remaining);
            yield return new WaitForSeconds(wait);
            remaining -= wait;
        }

        SetState(State.Idle);
        _talkRoutine = null;
    }
}
