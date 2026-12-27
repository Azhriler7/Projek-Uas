using System.Collections;
using UnityEngine;

public class MascotAnimationController : MonoBehaviour
{
    public enum State { Idle, Listen, Talk, Wave, Walk, Run, Jump }

    public State CurrentState { get; private set; } = State.Idle;

    [SerializeField] private float entryStartDelay = 0.3f;

    private Animator _animator;
    private Coroutine _talkRoutine;
    private Coroutine _greeting;
    private Coroutine _entryStartRoutine;
    private bool _waitingEntryStart;
    private Renderer[] _entryRenderers;
    private Material[] _normalMaterials;
    private bool[] _normalUpdateWhenOffscreen;
    private Material _entryMaterial;
    private Transform _ground;
    private Vector3 _savedLocalPos;
    private bool _hasSavedLocalPos;
    private float _entryPlayElapsed;
    private static readonly int EntryState = Animator.StringToHash("Base Layer.Entry");
    private static readonly int GroundPlane = Shader.PropertyToID("_GroundPlane");

    // Durasi satu klip Talk dari paket model, sekitar 3,4 detik.
    private const float TalkClipSeconds = 3.4f;

    public void PlayEntry(Transform ground, Texture2D atlas)
    {
        if (_animator == null || _animator.runtimeAnimatorController == null ||
            !_animator.HasState(0, EntryState) || atlas == null) return;

        FinishEntry();

        MascotBubble bubble = ground != null ? ground.GetComponentInChildren<MascotBubble>() : null;
        if (bubble != null) bubble.Hide();

        _ground = ground;

        Material templateMat = Resources.Load<Material>("Mascot/RakuEntryMat");
        if (templateMat != null && templateMat.shader != null && templateMat.shader.isSupported)
        {
            _entryMaterial = new Material(templateMat);
        }
        else
        {
            Shader shader = Resources.Load<Shader>("Mascot/RakuEntry");
            if (shader != null && shader.isSupported)
                _entryMaterial = new Material(shader);
        }

        if (_entryMaterial != null)
        {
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
        }

        ClearAllTriggers();

        // Tahan di frame 0 (daun di tanah) selama entryStartDelay detik agar render stabil dulu
        _savedLocalPos = transform.localPosition;
        _hasSavedLocalPos = true;

        _waitingEntryStart = true;
        _animator.applyRootMotion = true;
        _animator.speed = 0f;
        _animator.Play(EntryState, 0, 0f);
        _animator.Update(0f);
        UpdateGroundPlane();

        if (_entryStartRoutine != null) StopCoroutine(_entryStartRoutine);
        _entryStartRoutine = StartCoroutine(StartEntryAfterLagRoutine());
    }

    private IEnumerator StartEntryAfterLagRoutine()
    {
        // Wajib lewat 5 frame render dulu supaya cold-start / loading APK benar-benar selesai
        for (int i = 0; i < 5; i++)
            yield return null;

        // Pakai WaitForSeconds (bukan Realtime) agar tidak habis saat layar freeze loading
        if (entryStartDelay > 0f)
            yield return new WaitForSeconds(entryStartDelay);

        ClearAllTriggers();

        _entryPlayElapsed = 0f;
        _waitingEntryStart = false;
        _entryStartRoutine = null;

        if (_animator != null)
        {
            _animator.Play(EntryState, 0, 0f);
            _animator.speed = 1f;
            _animator.Update(0f);
        }
    }

    private void ClearAllTriggers()
    {
        if (_animator == null) return;
        _animator.ResetTrigger("Idle");
        _animator.ResetTrigger("Talk");
        _animator.ResetTrigger("Wave");
        _animator.ResetTrigger("Jump");
    }

    private void LateUpdate()
    {
        if (_entryMaterial == null) return;

        UpdateGroundPlane();

        if (_waitingEntryStart) return;

        _entryPlayElapsed += Time.deltaTime;
        if (_entryPlayElapsed < 0.25f) return;

        if (_animator.GetCurrentAnimatorStateInfo(0).fullPathHash != EntryState)
        {
            FinishEntry();
            if (CurrentState != State.Idle) SetState(CurrentState);
        }
    }

    private void UpdateGroundPlane()
    {
        if (_entryMaterial == null || _ground == null) return;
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
        _waitingEntryStart = false;

        if (_animator != null)
        {
            _animator.speed = 1f;
            _animator.applyRootMotion = false;
        }

        if (_hasSavedLocalPos)
        {
            transform.localPosition = _savedLocalPos;
            _hasSavedLocalPos = false;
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
    }

    private void OnDestroy()
    {
        FinishEntry();
    }

    public void Greet(MascotBubble bubble, string message, float seconds)
    {
        if (_greeting != null) StopCoroutine(_greeting);
        if (_entryMaterial == null)
        {
            if (bubble != null) bubble.ShowMessage(message);
            TalkFor(seconds);
            return;
        }
        _greeting = StartCoroutine(GreetAfterEntry(bubble, message, seconds));
    }

    private IEnumerator GreetAfterEntry(MascotBubble bubble, string message, float seconds)
    {
        while (_entryMaterial != null) yield return null;
        _greeting = null;
        if (bubble != null) bubble.ShowMessage(message);
        TalkFor(seconds);
    }

    public void Bind(Animator animator)
    {
        _animator = animator;
        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            _animator.SetFloat("Speed", 0f);
        }
    }

    public void SetState(State state)
    {
        CurrentState = state;
        if (_entryMaterial != null)
        {
            if (_greeting != null && state == State.Listen)
            {
                StopCoroutine(_greeting);
                _greeting = null;
            }
            return;
        }
        if (_animator == null || _animator.runtimeAnimatorController == null) return;

        switch (state)
        {
            case State.Idle:
            case State.Listen:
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

    public void TalkFor(float seconds)
    {
        if (_greeting != null)
        {
            StopCoroutine(_greeting);
            _greeting = null;
        }
        if (_talkRoutine != null) StopCoroutine(_talkRoutine);
        _talkRoutine = StartCoroutine(TalkRoutine(seconds));
    }

    private IEnumerator TalkRoutine(float seconds)
    {
        while (_entryMaterial != null) yield return null;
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