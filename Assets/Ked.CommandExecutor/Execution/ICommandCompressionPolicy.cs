/// <summary>
/// 실행기의 연출 실행 압축 여부를 제공.
/// 압축이 활성화되면 트윈을 즉시 최종 상태로 확정한다.
/// </summary>
public interface ICommandCompressionPolicy
{
    bool ShouldCompress { get; }
}