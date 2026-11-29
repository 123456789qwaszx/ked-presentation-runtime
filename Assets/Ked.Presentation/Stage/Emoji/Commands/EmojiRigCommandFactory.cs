using System;

public sealed class EmojiRigCommandFactory : INodeCommandFactory
{
    private readonly PresentationStage _stage;
    private readonly EmojiRigBuilder _builder;
    private readonly EmojiPlaybackSystem _playback;
    private readonly EmojiLocatorSystem _locators;

    // emoji가 이름으로 찾는 목록. 재생 중에 바뀔 수 있다 — UseLibrary.
    private EmojiLibrary _library;

    /// <param name="locators">로케이터의 자리를 푸는 곳 — 캐릭터 + 포즈별 표와 기본값을 든다.</param>
    public EmojiRigCommandFactory(
        PresentationStage stage,
        EmojiRigBuilder builder,
        EmojiLibrary library,
        EmojiPlaybackSystem playback,
        EmojiLocatorSystem locators)
    {
        _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        _stage = stage ?? throw new ArgumentNullException(nameof(stage));
        _builder = builder ?? throw new ArgumentNullException(nameof(builder));
        _library = library ?? EmojiLibrary.Empty;
        _locators = locators ?? throw new ArgumentNullException(nameof(locators));
    }

    /// <summary>
    /// 이모지 목록을 바꿔 든다 — 이 뒤에 만드는 emoji 커맨드부터 새 목록에서 찾는다. 이미 떠 있는 이모지는 제 정의로 끝까지 돈다.
    /// 부르는 곳은 조립 루트의 "작가 자산 다시 읽기" 하나다(에디터 재생 중 — docs/PLAN_author-asset-reload.md).
    /// </summary>
    public void UseLibrary(EmojiLibrary library)
    {
        _library = library ?? EmojiLibrary.Empty;
    }

    public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
    {
        command = spec switch
        {
            null => null,

            SetEmojiCommandSpec s => new SetEmojiCommand(_stage, _builder, _library, _playback, _locators, s),
            ClearEmojiCommandSpec s => new ClearEmojiCommand(_stage, _playback, s),

            _ => null
        };

        return command != null;
    }
}
