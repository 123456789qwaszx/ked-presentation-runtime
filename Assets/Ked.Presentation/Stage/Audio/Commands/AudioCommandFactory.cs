using System;
using UnityEngine;

public sealed class AudioCommandFactory : INodeCommandFactory
{
    private readonly AudioSystem _audio;

    public AudioCommandFactory(AudioSystem audio)
    {
        _audio = audio ? audio : throw new ArgumentNullException(nameof(audio));
    }

    public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
    {
        command = spec switch
        {
            null => null,

            PlayBgmCommandSpec s => new PlayBgmCommand(_audio, ResolveClip(s.directClip, s.clipKey), s.fadeDuration),
            StopBgmCommandSpec s => new StopBgmCommand(_audio, s.fadeDuration),

            PlaySfxCommandSpec s => new PlaySfxCommand(_audio, ResolveClip(s.directClip, s.clipKey)),
            StopAllSfxCommandSpec _ => new StopAllSfxCommand(_audio),
            
            PlayVoiceCommandSpec s => new PlayVoiceCommand(_audio, ResolveClip(s.directClip, s.clipKey)),
            StopVoiceCommandSpec _ => new StopVoiceCommand(_audio),

            _ => null
        };

        return command != null;
    }

    // 소리는 프로젝트의 assets/에서 읽는다(ProjectSounds — 키는 audio/<이름>). 없으면 ProjectSounds가 키마다 한 번 알리고 null —
    // 커맨드는 소리 없이 넘어간다(BgmPlayer · SfxPool · VoicePlayer가 null을 받지 않는다).
    private static AudioClip ResolveClip(AudioClip directClip, string clipKey)
        => directClip != null ? directClip : ProjectSounds.Resolve(clipKey);
}