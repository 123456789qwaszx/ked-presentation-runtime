// 지금 줄의 화면 작업을 끊는 자리 — 정지(ScenePresentation.StopAsync)가 부른다. 줄을 보이는 자리(LinePresentationHost)가 구현한다.
public interface ILineAborter
{
    void AbortCurrentLine();
}
