using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ked.Progression.Save;

// 슬롯 화면은 실제 저장소, 시나리오와 회차 전환을 모른다.
public interface ISaveSlots
{
    bool CanSave { get; }
    bool TryReadSlots(out IReadOnlyList<SaveSlotEntry> slots);
    bool CanLoad(string slotId);
    bool TryCreate();
    bool TryOverwrite(string slotId);
    Task<bool> LoadAsync(string slotId, Action onTransitionStarted = null);
}
