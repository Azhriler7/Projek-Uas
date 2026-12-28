using System.Collections;
using UnityEngine;

// Satu sumber suara 2D milik HUD AR. Tidak mengubah volume scene lain.
public sealed class RakuFeedback : MonoBehaviour
{
    private const string MuteKey = "Raku.EffectsMuted";
    private AudioSource _source;
    private AudioClip _soil, _pop, _ping;
    private RectTransform[] _leaves;
    private Coroutine _burst;
    public bool Muted { get; private set; }

    private void Awake()
    {
        Muted = PlayerPrefs.GetInt(MuteKey, 0) != 0;
        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _soil = Resources.Load<AudioClip>("Mascot/RakuSoil");
        _pop = Resources.Load<AudioClip>("Mascot/RakuPop");
        _ping = Resources.Load<AudioClip>("Mascot/RakuPing");
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
        PlayerPrefs.Save();
        if (Muted) _source.Stop();
        else Bubble();
    }

    private void Play(AudioClip clip, float gain)
    {
        if (!Muted && isActiveAndEnabled && clip != null) _source.PlayOneShot(clip, gain);
    }

    public void Soil() => Play(_soil, 0.82f);
    public void Bubble() => Play(_pop, 0.32f);

    public void Success(bool earned)
    {
        Play(_ping, 0.65f);
        if (!earned || !isActiveAndEnabled) return;
        if (_burst != null) StopCoroutine(_burst);
        _burst = StartCoroutine(RewardLeaves());
        HapticTick();
    }

    private IEnumerator RewardLeaves()
    {
        Transform target = transform.Find("SafeAreaRoot/TopBar/PointsPill");
        if (target == null) yield break;
        if (_leaves == null)
        {
            _leaves = new RectTransform[5];
            for (int i = 0; i < _leaves.Length; i++)
            {
                var leaf = new GameObject("RewardLeaf", typeof(RectTransform), typeof(RakuHudIcon))
                    .GetComponent<RakuHudIcon>();
                leaf.transform.SetParent(target, false);
                leaf.raycastTarget = false;
                leaf.symbol = RakuHudIcon.Symbol.Leaf;
                leaf.color = i % 2 == 0 ? new Color32(200, 244, 107, 255) : new Color32(255, 234, 136, 255);
                leaf.rectTransform.sizeDelta = new Vector2(42, 42);
                _leaves[i] = leaf.rectTransform;
            }
        }

        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.85f)
        {
            for (int i = 0; i < _leaves.Length; i++)
            {
                var leaf = _leaves[i];
                float u = Mathf.Clamp01((t - 0.04f * i) / 0.84f);
                float path = Mathf.Sin(Mathf.PI * u);
                leaf.anchoredPosition = new Vector2((i - 2) * 46f * path - 48f * u, -245f + 245f * u);
                leaf.localScale = Vector3.one * path;
                leaf.localRotation = Quaternion.Euler(0, 0, (i - 2) * 52f * (1f - u));
            }
            yield return null;
        }
        HideLeaves();
    }

    private void HideLeaves()
    {
        if (_leaves != null)
            foreach (var leaf in _leaves)
                if (leaf != null) leaf.localScale = Vector3.zero;
        _burst = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        HideLeaves();
        if (_source != null) _source.Stop();
    }

    // Gunakan feedback View agar mengikuti pengaturan haptik Android.
    private static void HapticTick()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (var current = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                        using (var window = current.Call<AndroidJavaObject>("getWindow"))
                        using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                        using (var constants = new AndroidJavaClass("android.view.HapticFeedbackConstants"))
                            view.Call<bool>("performHapticFeedback", constants.GetStatic<int>("CLOCK_TICK"));
                    }
                    catch (AndroidJavaException) { }
                }));
            }
        }
        catch (AndroidJavaException) { }
#endif
    }
}
