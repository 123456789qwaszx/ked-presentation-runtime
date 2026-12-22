using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Ked.Progression.Save;
using Newtonsoft.Json;
using UnityEngine;

// 진행과 연출을 한 슬롯에 담는다. 실제 호스트의 정지 및 복귀 정책은 IProgressionSaveHost가 정한다.
public sealed class ManualSaveFlow : ISaveSlots
{
    private readonly ProgressionSaveBridge _bridge;
    private readonly SaveSlotService _slots;
    private readonly PlaythroughForkService _fork;
    private readonly IProgressionSaveHost _host;

    // 템플릿별 수동 저장 제한은 이어하기와 편집기 이동을 끄지 않는다.
    public Func<bool> AllowManualSave { get; set; }
    public bool CanSave => _host.IsRunning && !_host.IsPreview && (AllowManualSave?.Invoke() ?? true);

    public ManualSaveFlow(ProgressionSaveBridge bridge, SaveSlotService slots,
        PlaythroughForkService fork, IProgressionSaveHost host)
    {
        _bridge = bridge;
        _slots = slots;
        _fork = fork;
        _host = host;
    }

    public bool TryReadSlots(out IReadOnlyList<SaveSlotEntry> slots)
    {
        try
        {
            slots = _slots.Slots;
            return true;
        }
        catch (Exception error) when (error is IOException || error is InvalidDataException
                                      || error is UnauthorizedAccessException || error is JsonException)
        {
            Debug.LogWarning($"[수동 저장] 저장 목록을 읽지 못했습니다. {error.Message}");
            slots = Array.Empty<SaveSlotEntry>();
            return false;
        }
    }

    public bool TryCreate() => Write(null);

    public bool TryOverwrite(string slotId) => !string.IsNullOrEmpty(slotId) && Write(slotId);

    private bool Write(string slotId)
    {
        if (!CanSave || !_bridge.TryCapture(out string point, out string preview))
            return false;

        var snapshot = _bridge.Coordinator.Capture();
        if (slotId == null)
            return _slots.Create(snapshot, _host.PendingPath, point, preview) != null;

        var slot = _slots.Find(slotId);
        return slot != null && _slots.Overwrite(slot.Id, snapshot, _host.PendingPath, point, preview, slot.Label) != null;
    }

    private bool TryReadSlot(string slotId, out SaveSlotEntry slot, out SaveSlotData data)
    {
        slot = null;
        data = null;
        try
        {
            slot = _slots.Find(slotId);
            if (slot == null)
                return false;

            data = _slots.Load(slotId);
            if (data == null || !_host.CanResumeScene(data.Checkpoint.ChapterId, data.Checkpoint.EpisodeId))
                return false;

            // 진행 저장은 연출 문자열의 의미를 모른다. 전환 전 검증만 하고 아직 적용하지 않는다.
            _bridge.PrepareRestore(data.HostState, data.LoadPlan, data.Checkpoint.ChapterId, false);
            return _bridge.CanRestoreTarget(data.Checkpoint.ChapterId, data.Checkpoint.EpisodeId, data.LoadPlan);
        }
        catch (Exception error) when (error is IOException || error is InvalidDataException ||
            error is UnauthorizedAccessException || error is JsonException || error is InvalidOperationException)
        {
            Debug.LogWarning($"[수동 저장] 슬롯 {slotId}을 읽지 못했습니다. {error.Message}");
            return false;
        }
    }

    public bool CanLoad(string slotId) => TryReadSlot(slotId, out _, out _);

    // true는 전환 요청이 수락되어 회차가 바뀌었음을 뜻한다. 목표 줄 도착은 이후 재생 중 일어난다.
    public async Task<bool> LoadAsync(string slotId, Action onTransitionStarted = null)
    {
        if (!TryReadSlot(slotId, out var slot, out var data))
            return false;

        bool changed = false;
        await _host.TransitionAndResumeAsync(() =>
        {
            _fork.ForkFromSaveSlot(slot, data);
            changed = true;
            onTransitionStarted?.Invoke();
        });
        return changed;
    }

    public bool CanForkFrom(in DialogueLogEntry entry) =>
        !_host.IsPreview && _fork.CanForkFrom(_bridge.Coordinator.Capture(), entry.lineSequence);

    public async Task ForkFromBacklogAsync(DialogueLogEntry entry, Action onTransitionStarted = null)
    {
        if (_host.IsPreview || !_host.IsRunning)
            return;

        var playthrough = _bridge.Coordinator.Capture();
        int sceneIndex = playthrough.FindSceneIndexBySerial(entry.lineSequence);
        if (sceneIndex < 0)
            return;

        var origin = playthrough.Scenes[sceneIndex];
        var checkpoint = origin.Checkpoint;
        if (!_host.CanResumeScene(checkpoint.ChapterId, checkpoint.EpisodeId))
            throw new InvalidDataException("이 장면을 열 수 없습니다.");

        _bridge.ReadPastUnit(entry, origin, out string backlog, out string point);
        var plan = point == null ? null : new SavedLoadPlan { HostState = point, Path = origin.Path };
        _bridge.PrepareRestore(backlog, plan, checkpoint.ChapterId, false);
        if (!_bridge.CanRestoreTarget(checkpoint.ChapterId, checkpoint.EpisodeId, plan))
            throw new InvalidDataException("이 기록에 해당하는 대사를 찾지 못했습니다.");

        await _host.TransitionAndResumeAsync(() =>
        {
            _fork.ForkFromScene(playthrough, sceneIndex, backlog, point);
            onTransitionStarted?.Invoke();
        });
    }
}
