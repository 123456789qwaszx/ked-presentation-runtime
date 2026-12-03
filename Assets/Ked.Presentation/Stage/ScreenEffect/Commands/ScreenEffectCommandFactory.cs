using System;

// 화면 효과 리그의 커맨드 — 띠 · 덮개 · 플래시 · 노이즈 · 비네트(모든 무대 위, 화면 전체).
public sealed class ScreenEffectCommandFactory : INodeCommandFactory
{
    private readonly ScreenEffectRig _screenEffects;
    private readonly ScreenFlashPresetDBSO _flashPresetDb;
    private readonly ScreenNoisePresetDBSO _noisePresetDb;
    private readonly ScreenVignettePresetDBSO _vignettePresetDb;
    private readonly ScreenCoverPresetDBSO _coverPresetDb;

    public ScreenEffectCommandFactory(
        ScreenEffectRig screenEffects,
        ScreenFlashPresetDBSO flashPresetDb,
        ScreenNoisePresetDBSO noisePresetDb,
        ScreenVignettePresetDBSO vignettePresetDb,
        ScreenCoverPresetDBSO coverPresetDb = null)
    {
        _screenEffects = screenEffects ? screenEffects : throw new ArgumentNullException(nameof(screenEffects));
        _flashPresetDb = flashPresetDb ? flashPresetDb : throw new ArgumentNullException(nameof(flashPresetDb));
        _noisePresetDb = noisePresetDb ? noisePresetDb : throw new ArgumentNullException(nameof(noisePresetDb));
        _vignettePresetDb = vignettePresetDb ? vignettePresetDb : throw new ArgumentNullException(nameof(vignettePresetDb));

        if (coverPresetDb == null)
        {
            UnityEngine.Debug.LogWarning(
                "[ScreenEffectCommandFactory] 덮개 프리셋(ScreenCoverPresetDBSO)이 연결되지 않았다. 코드 기본값(black · white)으로 덮는다 — " +
                "Create › CPS › ScreenEffect › Cover Preset DB로 에셋을 만들어 조립에 연결하면 색을 더할 수 있다.");
            coverPresetDb = ScreenCoverPresetDBSO.CreateDefault();
        }

        _coverPresetDb = coverPresetDb;
    }

    public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
    {
        command = spec switch
        {
            // 덮개 — 화면 전체를 덮고 걷는다(docs/PLAN_screen-cover.md)
            ScreenCoverCommandSpec s    => new ScreenCoverCommand(s, _screenEffects, _coverPresetDb),

            // 띠 — 화면 위아래의 검은 띠를 세우고 걷는다(docs/PLAN_screen-cover.md §8)
            ScreenBarsCommandSpec s     => new ScreenBarsCommand(s, _screenEffects),

            ScreenFlashCommandSpec s    => new ScreenFlashCommand(s, _screenEffects, _flashPresetDb),
            ScreenNoiseCommandSpec s    => new ScreenNoiseCommand(s, _screenEffects, _noisePresetDb),
            ScreenVignetteCommandSpec s => new ScreenVignetteCommand(s, _screenEffects, _vignettePresetDb),

            _ => null
        };

        return command != null;
    }
}