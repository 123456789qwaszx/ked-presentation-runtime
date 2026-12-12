using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

public sealed class LineVoiceController
{
    private const float LineEndFadeSeconds = 0.06f;
    private const string VoiceCommand = "voice";
    private const string StopVoiceCommand = "stop_voice";
    
    private readonly VoicePlayer _voice;
    
    private AudioClip _replayClip;
    
    public LineVoiceController(VoicePlayer voice)
    {
        _voice = voice;
    }

    // 현재 보이스가 재생 중인가.
    public bool IsPlaying => _voice != null && _voice.IsPlaying;

    // 백로그에서 다시 재생한 보이스가 아직 유효한가.
    public bool IsReplaying =>
        _replayClip != null 
        && IsPlaying 
        && _voice.CurrentClip == _replayClip;
    
    // 새 줄에 진입하면 이전 줄의 보이스를 끝낸다.
    public void EndPreviousLine()
    {
        _replayClip = null;
        _voice?.FadeOut(LineEndFadeSeconds);
    }

    // Start 앵커의 명령을 순서대로 해석해 줄의 최종 보이스를 결정한다.
    public static string FindLineVoiceKey(IReadOnlyList<LineAnchor> anchors)
    {
        if (anchors == null)
            return null;

        string key = null;

        foreach (LineAnchor anchor in anchors)
        {
            if (anchor.Kind != LineAnchorKind.Start)
                continue;

            foreach (AtCommand at in anchor.Commands)
            {
                StageCommand command = at.Command;

                switch (command.Name)
                {
                    case VoiceCommand:
                        key = command.Arg(0);
                        break;

                    case StopVoiceCommand:
                        key = null;
                        break;
                }
            }
        }

        return string.IsNullOrWhiteSpace(key) ? null : key;
    }

    // 백로그의 보이스를 다시 재생한다. 기존 보이스를 덮어쓴다.
    public bool Replay(string voiceKey)
    {
        if (string.IsNullOrWhiteSpace(voiceKey))
            return false;

        AudioClip clip = ProjectSounds.Resolve(voiceKey);

        if (clip == null)
            return false;

        _voice.Play(clip);
        _replayClip = clip;

        return true;
    }

    // 다시 듣기를 중단한다.
    public void StopReplay()
    {
        if (IsReplaying)
            _voice.FadeOut(LineEndFadeSeconds);

        _replayClip = null;
    }
}
