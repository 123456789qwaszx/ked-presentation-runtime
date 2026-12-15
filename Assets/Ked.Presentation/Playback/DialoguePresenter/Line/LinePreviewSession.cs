using System;
using System.Collections.Generic;
using System.Threading;
using Ked.Presentation.Core;
using UnityEngine;

// 정지한 줄 하나의 수명. 처음 여는 앵커에서 스펙을 만들고, 명령이 실제로 손대기 직전에
// 원래 값을 한 번만 읽는다. 장면을 다시 여는 기존 경로가 언제나 대체할 수 있어야 한다.
internal sealed class LinePreviewSession
{
    internal readonly struct Batch
    {
        public readonly List<(CommandSpecBase Spec, float Wait)> Cues;
        public readonly bool Partial;

        public Batch(List<(CommandSpecBase Spec, float Wait)> cues, bool partial)
        {
            Cues = cues;
            Partial = partial;
        }
    }

    private readonly string _lineId;
    private readonly CancellationToken _lifetime;
    private readonly LineTimePreview _preview;
    private readonly Func<LineAnchor, Batch> _read;
    private readonly Func<CommandSpecBase, Action> _capture;
    private readonly Func<CommandSpecBase, bool> _play;
    private readonly Dictionary<LineAnchor, Batch> _batches = new();
    private readonly List<(CommandSpecBase Spec, Action Restore)> _initial = new();
    private int _played;
    private bool _reusable;
    private bool _held;
    private bool _failed;
    public bool Partial { get; private set; }
    private Action<LineTimePreview> _text;
    private Action<bool> _setVisible;
    private bool _showing;

    public LinePreviewSession(string lineId, CancellationToken lifetime, IReadOnlyList<LineAnchor> anchors,
        Func<LineAnchor, Batch> read,
        Func<CommandSpecBase, Action> capture, Func<CommandSpecBase, bool> play)
    {
        _lineId = lineId;
        _lifetime = lifetime;
        _preview = new LineTimePreview(0, anchors, Open, Play, CommandTweens.TickMicroseconds);
        _read = read;
        _capture = capture;
        _play = play;
        // 앞 줄에서 넘어온 트윈은 이 줄의 복원 목록에 없다.
        _reusable = capture != null && !CommandTweens.HasActive;
    }

    public LineTimePreview Begin(long us)
    {
        Partial = false;
        _preview.Reset(us);
        return _preview;
    }

    private void Open(LineAnchor anchor, LineTimePreview preview)
    {
        if (!_batches.TryGetValue(anchor, out var batch))
        {
            batch = _read(anchor);
            _batches.Add(anchor, batch);
        }

        // 되감았을 때 아직 열리지 않은 앵커의 경고가 남지 않도록 매번 다시 모은다.
        Partial |= batch.Partial;
        foreach (var cue in batch.Cues)
            preview.Schedule(cue.Spec, cue.Wait);
    }

    private void Play(CommandSpecBase spec)
    {
        if (_reusable)
            _reusable = Remember(spec);

        if (!_play(spec))
        {
            Partial = true;
            _failed = true;
            _reusable = false;
        }
    }

    private bool Remember(CommandSpecBase spec)
    {
        // 같은 시각까지는 언제나 같은 명령 순서여야 한다.
        if (_played < _initial.Count)
            return ReferenceEquals(_initial[_played++].Spec, spec);

        try
        {
            Action restore = _capture(spec);
            if (restore == null)
                return false;

            _initial.Add((spec, restore));
            _played++;
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[시각 미리 보기] {spec.GetType().Name}의 기준 상태를 읽지 못했다. {error.Message}");
            return false;
        }
    }

    // 대사창이 한 번 준비되었으면 내용을 다시 넣지 않는다. 쌓이는 글과 말풍선도 한 번만 추가된다.
    public void Hold(Action<LineTimePreview> text, Action<bool> setVisible)
    {
        _text = text;
        _setVisible = setVisible;
        _showing = text != null;
        _held = true;
    }

    public bool TrySeek(string lineId, long us)
    {
        if (!_held || !_reusable || _lifetime.IsCancellationRequested || us < 0 || lineId != _lineId)
            return false;

        _held = false;
        try
        {
            CommandTweens.StopAll();
            // 같은 대상에 두 명령이 이어졌다면 나중 명령이 읽은 중간값부터 되돌려야 한다.
            while (_played > 0)
                _initial[--_played].Restore();

            LineTimePreview preview = Begin(us);
            bool show = preview.RunToStart();
            if (show)
            {
                // 처음 요청이 앞 앵커 안이었다면 아직 TMP와 줄의 표면이 없다.
                if (_text == null)
                    return false;
                _text(preview);
            }

            if (_failed || _lifetime.IsCancellationRequested)
                return false;

            if (_showing != show)
                _setVisible(show);
            _showing = show;
            _held = true;
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[시각 미리 보기] 줄을 다시 구성한다. {error.Message}");
            return false;
        }
    }
}
