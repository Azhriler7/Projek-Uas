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
        if (_animator == null) return;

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
        if (_talkRoutine != null) StopCoroutine(_talkRoutine);
        _talkRoutine = StartCoroutine(TalkRoutine(seconds));
    }

    private IEnumerator TalkRoutine(float seconds)
    {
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
