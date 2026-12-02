using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 깊이 리그 도구(Ked/깊이 리그) — 깊이 숫자 하나가 크기 · Y를 모는 곡선을, 재생 중인 화면을 보면서 잡는다(docs/PLAN_slot-depth.md §4).
///
///   1. 재생 중에 슬롯을 고르고 깊이 슬라이더를 민다 — 그 슬롯이 곡선대로 커지고 내려온다(카메라 반응 · 그리는 차례도 따라온다).
///   2. 그 깊이에서 배율 · Y를 밀어 화면에서 맞춘다(그 슬롯에만 잠깐 얹는다 — 곡선은 아직 그대로다).
///   3. "이 깊이에 키 잡기"로 곡선에 적는다 — 에셋(CharacterDepthTuningSO)이 바뀌고, 서 있는 슬롯이 모두 새 곡선으로 다시 선다.
///
/// 곡선은 프로젝트에 하나다(D10). 고친 뒤 툴 · 폴드가 같은 값을 보게 덤프를 다시 낸다(Ked/U12/Export Presentation Tuning Dump — presets/depth.json).
/// 재생 전에는 곡선과 키 표만 보인다. 무대는 씬에서 IDepthRigSource(조립)를 찾아 받는다.
/// </summary>
public sealed class DepthRigWindow : EditorWindow
{
    private const float SliderMin = 0f;
    private const float SliderMax = 24f;      // 설계 구간은 0 ~ 20 — 그 너머(외삽)도 조금 볼 수 있게
    private const float SameKeyEpsilon = 0.01f;

    private static readonly (string label, float level)[] Marks =
    {
        ("far", DepthLevelLabels.Far),
        ("back", DepthLevelLabels.Back),
        ("mid", DepthLevelLabels.Mid),
        ("front", DepthLevelLabels.Front),
        ("close", DepthLevelLabels.Close),
    };

    private CharacterDepthTuningSO _tuning;
    private string _slotKey;
    private float _level = DepthLevelLabels.Mid;

    // 그 깊이에서 밀어 보는 값 — 키를 잡기 전까지는 고른 슬롯에만 얹힌다.
    private float _scale = 1f;
    private float _y;
    private bool _previewDirty;

    private Vector2 _scroll;
    private readonly List<KeyValuePair<string, CharacterRigRefs>> _rigs = new();

    [MenuItem("Ked/깊이 리그")]
    private static void Open() => GetWindow<DepthRigWindow>("깊이 리그");

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
    }

    private void OnPlayModeChanged(PlayModeStateChange change)
    {
        _slotKey = null;
        _previewDirty = false;
        Repaint();
    }

    // 재생 중에는 슬롯이 서고 사라진다 — 목록이 따라가게 다시 그린다.
    private void OnInspectorUpdate()
    {
        if (Application.isPlaying)
            Repaint();
    }

    private void OnGUI()
    {
        IDepthRigSource source = FindSource();

        if (_tuning == null)
            _tuning = source?.DepthRigTuning != null ? source.DepthRigTuning : FindTuningAsset();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        _tuning = (CharacterDepthTuningSO)EditorGUILayout.ObjectField("깊이 곡선", _tuning, typeof(CharacterDepthTuningSO), false);

        if (_tuning == null)
        {
            EditorGUILayout.HelpBox("깊이 곡선 에셋(CharacterDepthTuningSO)을 넣는다.", MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        EditorGUILayout.Space();
        DrawStage(source);

        EditorGUILayout.Space();
        DrawKeyEditor(source);

        EditorGUILayout.Space();
        DrawCurves();

        EditorGUILayout.Space();
        DrawKeyTable(source);

        EditorGUILayout.EndScrollView();
    }

    // ── 1. 슬롯과 깊이 ───────────────────────────────────────────────

    private void DrawStage(IDepthRigSource source)
    {
        EditorGUILayout.LabelField("슬롯의 깊이", EditorStyles.boldLabel);

        if (!TryGetSelectedRig(source, out CharacterRigRefs rig))
        {
            DrawLevelSlider(null, source);
            return;
        }

        DrawLevelSlider(rig, source);
    }

    private bool TryGetSelectedRig(IDepthRigSource source, out CharacterRigRefs rig)
    {
        rig = null;

        if (!Application.isPlaying || source?.DepthRigStage == null || source.DepthRigSystem == null)
        {
            EditorGUILayout.HelpBox(
                "재생 중에 슬롯을 고르면 깊이를 밀어 화면에서 볼 수 있다. 지금은 곡선과 키만 고친다.",
                MessageType.Info);
            return false;
        }

        _rigs.Clear();
        source.DepthRigStage.characterRigs.CollectAliveRigEntries(_rigs);

        // 크기를 깊이에 맡기는 슬롯만 — 배경 · 컷인 판 · 팝업 그림은 그려진 크기 그대로 선다.
        _rigs.RemoveAll(pair => !pair.Value.DepthDrivesSize);
        _rigs.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

        if (_rigs.Count == 0)
        {
            EditorGUILayout.HelpBox("서 있는 인물 슬롯이 없다 — 대본을 인물이 선 줄까지 넘긴다.", MessageType.Info);
            return false;
        }

        string[] names = new string[_rigs.Count];
        int selected = 0;

        for (int i = 0; i < _rigs.Count; i++)
        {
            names[i] = $"{_rigs[i].Key}   (깊이 {_rigs[i].Value.Depth:0.##})";

            if (_rigs[i].Key == _slotKey)
                selected = i;
        }

        int picked = EditorGUILayout.Popup("슬롯", selected, names);

        if (_rigs[picked].Key != _slotKey)
        {
            // 슬롯을 바꾸면 그 슬롯의 지금 깊이에서 시작한다.
            _slotKey = _rigs[picked].Key;
            _level = source.DepthRigSystem.IntentOf(_rigs[picked].Value);
            SyncPreviewToCurve();
        }

        rig = _rigs[picked].Value;
        return true;
    }

    private void DrawLevelSlider(CharacterRigRefs rig, IDepthRigSource source)
    {
        EditorGUI.BeginChangeCheck();
        float level = EditorGUILayout.Slider("깊이", _level, SliderMin, SliderMax);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PrefixLabel(" ");

        foreach ((string label, float mark) in Marks)
        {
            if (GUILayout.Button($"{label} {mark:0}", EditorStyles.miniButton))
                level = mark;
        }

        EditorGUILayout.EndHorizontal();

        if (!EditorGUI.EndChangeCheck() && Mathf.Approximately(level, _level))
            return;

        _level = level;
        SyncPreviewToCurve();

        // 깊이 시스템으로 맞춘다 — 크기 · Y · 카메라 반응 · 그리는 차례가 함께 따라온다.
        if (rig != null)
            source.DepthRigSystem.Snap(rig, _level);
    }

    // ── 2. 그 깊이의 값을 밀어 보고 키를 잡는다 ──────────────────────

    private void DrawKeyEditor(IDepthRigSource source)
    {
        EditorGUILayout.LabelField($"깊이 {_level:0.##}의 값", EditorStyles.boldLabel);

        CharacterRigRefs rig = SelectedRigOrNull(source);

        EditorGUI.BeginChangeCheck();
        float scale = EditorGUILayout.Slider("배율", _scale, 0.2f, 3f);
        float y = EditorGUILayout.Slider("Y (px)", _y, -1600f, 800f);

        if (EditorGUI.EndChangeCheck())
        {
            _scale = scale;
            _y = y;
            _previewDirty = true;

            // 고른 슬롯에만 잠깐 얹는다 — 곡선은 키를 잡을 때 바뀐다. 깊이를 다시 밀면 곡선의 값으로 돌아간다.
            if (rig != null)
            {
                rig.CharacterPortrait_DepthOffset.anchoredPosition = new Vector2(0f, _y);
                rig.CharacterPortrait_DepthScale.localScale = new Vector3(_scale, _scale, 1f);
            }
        }

        CharacterDepthPresetValue onCurve = _tuning.ResolveLevel(_level);
        EditorGUILayout.LabelField("곡선의 값", $"배율 {onCurve.depthScale:0.###} · Y {onCurve.depthY.y:0.#}");

        EditorGUILayout.BeginHorizontal();

        using (new EditorGUI.DisabledScope(!_previewDirty && HasKeyAt(_level)))
        {
            if (GUILayout.Button(HasKeyAt(_level) ? "이 깊이의 키 고치기" : "이 깊이에 키 잡기"))
                SetKey(source);
        }

        using (new EditorGUI.DisabledScope(!_previewDirty))
        {
            if (GUILayout.Button("곡선의 값으로 되돌리기"))
            {
                SyncPreviewToCurve();
                Reapply(source);
            }
        }

        using (new EditorGUI.DisabledScope(!HasKeyAt(_level) || _tuning.level.scaleCurve.length <= 2))
        {
            if (GUILayout.Button("이 깊이의 키 지우기"))
                RemoveKey(source);
        }

        EditorGUILayout.EndHorizontal();

        if (_previewDirty)
            EditorGUILayout.HelpBox("밀어 본 값은 아직 곡선에 없다 — 키를 잡아야 남는다.", MessageType.None);
    }

    private void SetKey(IDepthRigSource source)
    {
        Undo.RecordObject(_tuning, "깊이 곡선의 키 잡기");

        PutKey(_tuning.level.scaleCurve, _level, _scale);
        PutKey(_tuning.level.yCurve, _level, _y);

        EditorUtility.SetDirty(_tuning);
        _previewDirty = false;

        Reapply(source);
    }

    private void RemoveKey(IDepthRigSource source)
    {
        Undo.RecordObject(_tuning, "깊이 곡선의 키 지우기");

        DropKey(_tuning.level.scaleCurve, _level);
        DropKey(_tuning.level.yCurve, _level);

        EditorUtility.SetDirty(_tuning);

        SyncPreviewToCurve();
        Reapply(source);
    }

    // 같은 깊이에 키가 있으면 값만 바꾸고, 없으면 더한다. 접선은 이웃 키 사이를 부드럽게 잇는다.
    private static void PutKey(AnimationCurve curve, float level, float value)
    {
        int index = IndexOfKey(curve, level);

        if (index >= 0)
        {
            Keyframe key = curve[index];
            key.value = value;
            index = curve.MoveKey(index, key);
        }
        else
        {
            index = curve.AddKey(level, value);
        }

        if (index < 0)
            return;

        for (int i = Mathf.Max(0, index - 1); i <= Mathf.Min(curve.length - 1, index + 1); i++)
            curve.SmoothTangents(i, 0f);
    }

    private static void DropKey(AnimationCurve curve, float level)
    {
        int index = IndexOfKey(curve, level);

        if (index >= 0 && curve.length > 2)
            curve.RemoveKey(index);
    }

    private static int IndexOfKey(AnimationCurve curve, float level)
    {
        for (int i = 0; i < curve.length; i++)
        {
            if (Mathf.Abs(curve[i].time - level) <= SameKeyEpsilon)
                return i;
        }

        return -1;
    }

    private bool HasKeyAt(float level)
        => IndexOfKey(_tuning.level.scaleCurve, level) >= 0 || IndexOfKey(_tuning.level.yCurve, level) >= 0;

    // ── 3. 곡선과 키 표 ──────────────────────────────────────────────

    private void DrawCurves()
    {
        EditorGUILayout.LabelField("곡선 (가로 = 깊이)", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        AnimationCurve scale = EditorGUILayout.CurveField("배율", _tuning.level.scaleCurve, GUILayout.Height(60f));
        AnimationCurve y = EditorGUILayout.CurveField("Y", _tuning.level.yCurve, GUILayout.Height(60f));

        if (!EditorGUI.EndChangeCheck())
            return;

        Undo.RecordObject(_tuning, "깊이 곡선 고치기");
        _tuning.level.scaleCurve = scale;
        _tuning.level.yCurve = y;
        EditorUtility.SetDirty(_tuning);

        SyncPreviewToCurve();
        Reapply(FindSource());
    }

    private void DrawKeyTable(IDepthRigSource source)
    {
        EditorGUILayout.LabelField("키", EditorStyles.boldLabel);

        // 두 곡선의 키 자리를 합쳐 깊이 순으로 — 한쪽에만 키가 있는 깊이도 보인다.
        List<float> levels = new();
        CollectKeyLevels(_tuning.level.scaleCurve, levels);
        CollectKeyLevels(_tuning.level.yCurve, levels);
        levels.Sort();

        foreach (float level in levels)
        {
            CharacterDepthPresetValue value = _tuning.ResolveLevel(level);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"깊이 {level:0.##}{MarkOf(level)}", GUILayout.Width(120f));
            EditorGUILayout.LabelField($"배율 {value.depthScale:0.###}", GUILayout.Width(90f));
            EditorGUILayout.LabelField($"Y {value.depthY.y:0.#}", GUILayout.Width(90f));

            if (GUILayout.Button("여기로", EditorStyles.miniButton, GUILayout.Width(60f)))
            {
                _level = level;
                SyncPreviewToCurve();

                CharacterRigRefs rig = SelectedRigOrNull(source);
                if (rig != null)
                    source.DepthRigSystem.Snap(rig, _level);
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.HelpBox(
            "고친 곡선은 에셋에 바로 남는다(재생을 멈춰도). 툴 · 폴드가 같은 값을 보게 덤프를 다시 낸다 — Ked/U12/Export Presentation Tuning Dump.",
            MessageType.None);
    }

    private static void CollectKeyLevels(AnimationCurve curve, List<float> levels)
    {
        for (int i = 0; i < curve.length; i++)
        {
            float time = curve[i].time;
            bool known = false;

            for (int k = 0; k < levels.Count; k++)
            {
                if (Mathf.Abs(levels[k] - time) <= SameKeyEpsilon)
                {
                    known = true;
                    break;
                }
            }

            if (!known)
                levels.Add(time);
        }
    }

    private static string MarkOf(float level)
    {
        foreach ((string label, float mark) in Marks)
        {
            if (Mathf.Abs(mark - level) <= SameKeyEpsilon)
                return $" ({label})";
        }

        return string.Empty;
    }

    // ── 화면에 다시 얹기 ─────────────────────────────────────────────

    private void SyncPreviewToCurve()
    {
        CharacterDepthPresetValue value = _tuning.ResolveLevel(_level);

        _scale = value.depthScale;
        _y = value.depthY.y;
        _previewDirty = false;
    }

    // 곡선이 바뀌었다 — 서 있는 슬롯을 모두 제 깊이로 다시 세운다(깊이 시스템이 새 곡선에서 다시 푼다).
    private void Reapply(IDepthRigSource source)
    {
        if (!Application.isPlaying || source?.DepthRigStage == null || source.DepthRigSystem == null)
            return;

        _rigs.Clear();
        source.DepthRigStage.characterRigs.CollectAliveRigEntries(_rigs);

        for (int i = 0; i < _rigs.Count; i++)
        {
            CharacterRigRefs rig = _rigs[i].Value;

            if (!rig.DepthDrivesSize)
                continue;

            float level = _rigs[i].Key == _slotKey ? _level : source.DepthRigSystem.IntentOf(rig);
            source.DepthRigSystem.Snap(rig, level);
        }
    }

    private CharacterRigRefs SelectedRigOrNull(IDepthRigSource source)
    {
        if (!Application.isPlaying || source?.DepthRigStage == null || string.IsNullOrEmpty(_slotKey))
            return null;

        return source.DepthRigStage.characterRigs.TryPeekRig(_slotKey, out CharacterRigRefs rig) && rig != null && rig.RigRoot != null
            ? rig
            : null;
    }

    // ── 찾기 ─────────────────────────────────────────────────────────

    private static IDepthRigSource FindSource()
    {
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IDepthRigSource source)
                return source;
        }

        return null;
    }

    private static CharacterDepthTuningSO FindTuningAsset()
    {
        string[] guids = AssetDatabase.FindAssets($"t:{nameof(CharacterDepthTuningSO)}");

        return guids.Length > 0
            ? AssetDatabase.LoadAssetAtPath<CharacterDepthTuningSO>(AssetDatabase.GUIDToAssetPath(guids[0]))
            : null;
    }
}
