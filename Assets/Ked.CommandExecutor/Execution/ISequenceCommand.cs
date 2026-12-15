using System.Collections;

// 한 묶음에서 어느 스펙이 언제 실행에 들어갔는지 관찰한다.
// 번호는 팩토리가 거절한 스펙도 포함한 원래 목록의 인덱스다.
public interface ICommandBatchObserver
{
    void OnCommandStarting(int specIndex, bool compressed);
    void OnBatchFinished();
}

public interface ISequenceCommand
{
    bool WaitForCompletion { get; }
    IEnumerator Execute(CommandRunScope scope);
}