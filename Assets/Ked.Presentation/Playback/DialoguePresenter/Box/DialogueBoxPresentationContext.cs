using Ked.Presentation.Core;

public sealed class DialogueBoxPresentationContext
{
    public LinePresentationRun Run { get; }
    public bool UseImmediateTransition { get; }

    public string Text { get; }
    // 화자 이름 자리까지 든 글 — 화자 이름까지 글로 보이는 표면(쌓이는 글 — LineSurfaceTraits.KeepsCharacterName)이 쓴다.
    public string FullText { get; }
    public string CharacterName { get; }
    public bool HasCharacterName { get; }
    public string[] Metadata { get; }

    /// <param name="tags">줄의 꼬리표(LinePresentationContext.Tags — #line: 제외). 대사창의 종류 · 전환을 여기서 읽는다.</param>
    public DialogueBoxPresentationContext(
        EpisodeLine line,
        string[] tags,
        LinePresentationRun run,
        bool useImmediateTransition)
    {
        Run = run;
        UseImmediateTransition = useImmediateTransition;

        Text = line.Body ?? string.Empty;
        FullText = line.Text ?? string.Empty;
        CharacterName = line.Speaker ?? string.Empty;
        HasCharacterName = !string.IsNullOrWhiteSpace(CharacterName);
        Metadata = tags ?? System.Array.Empty<string>();
    }
}