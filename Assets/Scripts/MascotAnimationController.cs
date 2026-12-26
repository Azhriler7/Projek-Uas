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
    private Renderer[] _entryRenderers;
    private Material[] _normalMaterials;
    private bool[] _normalUpdateWhenOffscreen;
    private Material _entryMaterial;
    private Transform _ground;
    private static readonly int EntryState = Animator.StringToHash("Base Layer.Entry");
    private static readonly int GroundPlane = Shader.PropertyToID("_GroundPlane");

    public void PlayEntry(Transform ground, Texture2D atlas)
    {
        if (_animator == null || _animator.runtimeAnimatorController == null ||
            !_animator.HasState(0, EntryState) || atlas == null) return;

        Shader shader = Resources.Load<Shader>("Mascot/RakuEntry");
        if (shader == null || !shader.isSupported) return;

        MascotBubble bubble = ground.GetComponentInChildren<MascotBubble>();
        if (bubble != null) bubble.Hide();

        _ground = ground;
        _entryMaterial = new Material(shader);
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
        _animator.applyRootMotion = true;
        _animator.Play(EntryState, 0, 0f);
        _animator.Update(0f);
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (_entryMaterial == null) return;
        if (_animator.GetCurrentAnimatorStateInfo(0).fullPathHash != EntryState)
        {
            FinishEntry();
            if (CurrentState != State.Idle) SetState(CurrentState);
            return;
        }

        Vector3 normal = _ground.up;
        _entryMaterial.SetVector(GroundPlane,
            new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, _ground.position)));
    }

    private void FinishEntry()
    {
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
        if (_animator != null) _animator.applyRootMotion = false;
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


    // Durasi satu klip Talk dari paket model, sekitar 3,4 detik.
    private const float TalkClipSeconds = 3.4f;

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
