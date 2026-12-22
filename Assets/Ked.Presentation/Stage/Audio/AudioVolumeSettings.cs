using UnityEngine;
using UnityEngine.Audio;

public sealed class AudioVolumeSettings
{
    private const string KeyBgm   = "Volume_BGM";
    private const string KeyVoice = "Volume_Voice";
    private const string KeySfx   = "Volume_SFX";

    private const float DefaultVolume = 0.8f;

    private readonly AudioMixer _mixer;

    public float BgmVolume   { get; private set; }
    public float VoiceVolume { get; private set; }
    public float SfxVolume   { get; private set; }

    private readonly string _scope;

    public AudioVolumeSettings(AudioMixer mixer, string scope = "")
    {
        _mixer = mixer;
        _scope = scope ?? "";
    }

    // Restore saved values and apply them to the mixer.
    public void Load()
    {
        BgmVolume   = PlayerPrefs.GetFloat(_scope + KeyBgm, PlayerPrefs.GetFloat(KeyBgm, DefaultVolume));
        VoiceVolume = PlayerPrefs.GetFloat(_scope + KeyVoice, PlayerPrefs.GetFloat(KeyVoice, DefaultVolume));
        SfxVolume   = PlayerPrefs.GetFloat(_scope + KeySfx, PlayerPrefs.GetFloat(KeySfx, DefaultVolume));

        ApplyToMixer(BgmVolume,   "BGMVolume");
        ApplyToMixer(VoiceVolume, "VoiceVolume");
        ApplyToMixer(SfxVolume,   "SFXVolume");
    }

    public void SetBgmVolume(float value)
    {
        BgmVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(_scope + KeyBgm, BgmVolume);
        ApplyToMixer(BgmVolume, "BGMVolume");
    }

    public void SetVoiceVolume(float value)
    {
        VoiceVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(_scope + KeyVoice, VoiceVolume);
        ApplyToMixer(VoiceVolume, "VoiceVolume");
    }

    public void SetSfxVolume(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(_scope + KeySfx, SfxVolume);
        ApplyToMixer(SfxVolume, "SFXVolume");
    }

    private void ApplyToMixer(float linearValue, string exposedParam)
    {
        float dB = linearValue <= 0.0001f
            ? -80f
            : Mathf.Log10(linearValue) * 20f;

        _mixer.SetFloat(exposedParam, dB);
    }
}