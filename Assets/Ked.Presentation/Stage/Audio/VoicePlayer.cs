// Voice policy: single channel; no overlap; newest request wins.
// 보이스는 줄 소속 이벤트다 — 줄이 바뀌면 재생 쪽이 FadeOut으로 끝낸다. 믹서의 채널 음량 위에 화자별 음량과 페이드를 적용한다.
using System.Collections;
using UnityEngine;

public sealed class VoicePlayer
{
    private readonly AudioSource _source;
    private readonly MonoBehaviour _host;
    private readonly float _baseVolume = 1f;

    // 페이드의 길이를 재는 시계 — 줄이 넘어가는 박자와 같은 배율로 흐른다(느린 배속). 목소리의 빠르기는 건드리지 않는다.
    private readonly PlaybackClock _clock;

    private Coroutine _fadeRoutine;
    public string SpeakerId { get; set; }
    public System.Func<string, float> SpeakerGain { get; set; }

    public void RefreshVolume()
    {
        if (_source != null && _fadeRoutine == null)
            _source.volume = _baseVolume * Mathf.Clamp01(SpeakerGain?.Invoke(SpeakerId) ?? 1f);
    }

    public AudioClip CurrentClip
    {
        get
        {
            if (_source == null)
                return null;

            return _source.clip;
        }
    }

    public bool IsPlaying
    {
        get
        {
            if (_source == null)
                return false;

            return _source.isPlaying;
        }
    }

    public VoicePlayer(AudioSource source, MonoBehaviour host, PlaybackClock clock)
    {
        _source = source;
        _host = host;
        _clock = clock;

        if (_source == null)
        {
            Debug.LogWarning("[VoicePlayer] source is null.");
            return;
        }

        _source.loop = false;
        _baseVolume = _source.volume;
    }

    // Interrupt-and-replace policy.
    // A new voice clip stops the previous one immediately.
    public void Play(AudioClip clip)
    {
        if (clip == null)
        {
            Debug.LogWarning("[VoicePlayer] clip is null.");
            return;
        }

        if (_source == null)
            return;

        StopFade();
        _source.Stop();
        RefreshVolume();
        _source.clip = clip;
        _source.Play();
    }

    public void Stop()
    {
        if (_source == null)
            return;

        StopFade();
        _source.Stop();
        _source.clip = null;
        _source.volume = _baseVolume;
    }

    // 짧게 줄이며 끝낸다. 재생 중이 아니면 Stop과 같다.
    public void FadeOut(float duration)
    {
        if (_source == null)
            return;

        if (!_source.isPlaying || duration <= 0f || _host == null)
        {
            Stop();
            return;
        }

        StopFade();
        _fadeRoutine = _host.StartCoroutine(FadeOutRoutine(duration));
    }

    private IEnumerator FadeOutRoutine(float duration)
    {
        float elapsed     = 0f;
        float startVolume = _source.volume;

        while (elapsed < duration)
        {
            elapsed += _clock.DeltaTime;
            _source.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _fadeRoutine = null;
        Stop();
    }

    private void StopFade()
    {
        if (_fadeRoutine == null)
            return;

        _host.StopCoroutine(_fadeRoutine);
        _fadeRoutine = null;
    }
}
