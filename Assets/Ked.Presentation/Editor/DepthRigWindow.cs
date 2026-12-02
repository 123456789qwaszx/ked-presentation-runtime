using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 깊이 리그 도구(Ked/깊이 리그) — 깊이 숫자 하나가 크기 · Y를 모는 곡선을, 재생 중인 화면을 보면서 잡는다(docs/PLAN_slot-depth.md §4).
///
///   1. 재생 중에 슬롯을 고르고 깊이 슬라이더를 민다 — 그 슬롯이 곡선대로 커지고 내려온다(카메라 반응 · 그리는 차례도 따라온다).
///   2. 그 깊이에서 배율 · Y를 밀어 화면에서 맞춘다(그 슬롯에만 잠깐 얹는다 — 곡선은 아직 그대로다).
///   3. "이 깊이에 앵커 잡기"로 에셋(CharacterDepthTuningSO)에 적는다 — 서 있는 슬롯이 모두 새 곡선으로 다시 선다.
///
/// 데이터는 앵커(깊이 · 배율 · Y)의 목록 하나다. 앵커 사이는 코어 AnchorCurve가 값만으로 부드럽게 잇는다 — 접선을 손대지 않는다.
/// 곡선은 프로젝트에 하나다(D10). 고친 뒤 툴 · 폴드가 같은 값을 보게 덤프를 다시 낸다(Ked/U12/Export Presentation Tuning Dump — presets/depth.json).
/// 재생 전에는 앵커 표와 곡선의 모양만 보인다. 무대는 씬에서 IDepthRigSource(조립)를 찾아 받는다.
///
/// 슬라이더(깊이 · 배율 · Y)도 되돌리기(Ctrl+Z)에 든다 — 창이 제 값을 Undo에 적고, 되돌아오면 화면에 다시 얹는다.
/// </summary>
public sealed class DepthRigWindow : EditorWindow
{
    private const float SliderMin = 0f;
    private const float SliderMax = 24f;      // 설계 구간은 0 ~ 20 — 그 너머(외삽)도 조금 볼 수 있게
    private const float SameDepthEpsilon = 0.01f;
    private const int CurveSamples = 49;      // 곡선의 모양을 그릴 때 0 ~ 24를 0.5 간격으로

    private static readonly (string label, float level)[] Marks =
    {
        ("far", DepthLevelLabels.Far),
        ("back", DepthLevelLabels.Back),
        ("mid", DepthLevelLabels.Mid),
        ("front", DepthLevelLabels.Front),
        ("close", DepthLevelLabels.Close),
    };

    private CharacterDepthTuningSO _tuning;

    // 되돌리기에 드는 값 — 직렬화되어야 Undo가 적는다.
    [SerializeField] private string _slotKey;
    [SerializeField] private float _level = DepthLevelLabels.Mid;

    // 그 깊이에서 밀어 보는 값 — 앵커를 잡기 전까지는 고른 슬롯에만 얹힌다.
    [SerializeField] private float _scale = 1f;
    [SerializeField] private float _y;
    [SerializeField] private bool _previewDirty;

    // 마지막으로 무대에 얹었을 때의 앵커 — 달라졌으면 서 있는 인물을 모두 다시 세운다.
    private int _appliedAnchorsHash;

    private Vector2 _scroll;
    private readonly List<KeyValuePair<string, CharacterRigRefs>> _rigs = new();

    [MenuItem("Ked/깊이 리그")]
    private static void Open() => GetWindow<DepthRigWindow>("깊이 리그");

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Undo.undoRedoPerformed += OnUndoRedo;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    private void OnPlayModeChanged(PlayModeStateChange change)
    {
        _slotKey = null;
        _previewDirty = false;
        Repaint();
    }

    // 되돌리기 · 다시 하기 — 창의 값과 에셋의 앵커가 돌아왔다. 화면을 그 값으로 다시 맞춘다.
    private void OnUndoRedo()
    {
        if (_tuning != null)
            _tuning.Invalidate();

        ApplyToStage(FindSource());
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

        // 창을 처음 열었을 때는 지금 앵커가 이미 무대에 얹혀 있다고 본다.
        if (_appliedAnchorsHash == 0)
            _appliedAnchorsHash = HashOfAnchors();

        EditorGUILayout.Space();
        DrawStage(source);

        EditorGUILayout.Space();
        DrawAnchorEditor(source);

        EditorGUILayout.Space();
        DrawAnchorTable(source);

        EditorGUILayout.Space();
        DrawCurveShape();

        EditorGUILayout.EndScrollView();
    }

    // ── 1. 슬롯과 깊이 ───────────────────────────────────────────────

    private void DrawStage(IDepthRigSource source)
    {
        EditorGUILayout.LabelField("슬롯의 깊이", EditorStyles.boldLabel);

        DrawSlotPicker(source);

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

        GoToLevel(source, level, "깊이 밀기");
    }

    private void DrawSlotPicker(IDepthRigSource source)
    {
        if (!IsLive(source))
        {
            EditorGUILayout.HelpBox(
                "재생 중에 슬롯을 고르면 깊이를 밀어 화면에서 볼 수 있다. 지금은 앵커만 고친다.",
                MessageType.Info);
            return;
        }

        CollectActorRigs(source);

        if (_rigs.Count == 0)
        {
            EditorGUILayout.HelpBox("서 있는 인물 슬롯이 없다 — 대본을 인물이 선 줄까지 넘긴다.", MessageType.Info);
            return;
        }

        string[] names = new string[_rigs.Count];
        int selected = -1;

        for (int i = 0; i < _rigs.Count; i++)
        {
            names[i] = $"{_rigs[i].Key}   (깊이 {_rigs[i].Value.Depth:0.##})";

            if (_rigs[i].Key == _slotKey)
                selected = i;
        }

        int picked = EditorGUILayout.Popup("슬롯", Mathf.Max(0, selected), names);

        if (picked == selected)
            return;

        // 슬롯을 바꾸면 그 슬롯의 지금 깊이에서 시작한다.
        Undo.RecordObject(this, "깊이 리그 — 슬롯 고르기");
        _slotKey = _rigs[picked].Key;
        _level = source.DepthRigSystem.IntentOf(_rigs[picked].Value);
        SyncPreviewToCurve();
    }

    private void GoToLevel(IDepthRigSource source, float level, string undoName)
    {
        Undo.RecordObject(this, $"깊이 리그 — {undoName}");

        _level = level;
        SyncPreviewToCurve();
        ApplyToStage(source);
    }

    // ── 2. 그 깊이의 값을 밀어 보고 앵커를 잡는다 ────────────────────

    private void DrawAnchorEditor(IDepthRigSource source)
    {
        EditorGUILayout.LabelField($"깊이 {_level:0.##}의 값", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        float scale = EditorGUILayout.Slider("배율", _scale, 0.2f, 3f);
        float y = EditorGUILayout.Slider("Y (px)", _y, -1600f, 800f);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(this, "깊이 리그 — 값 밀기");

            _scale = scale;
            _y = y;
            _previewDirty = true;

            ApplyToStage(source);
        }

        CharacterDepthPresetValue onCurve = _tuning.ResolveLevel(_level);
        EditorGUILayout.LabelField("곡선의 값", $"배율 {onCurve.depthScale:0.###} · Y {onCurve.depthY.y:0.#}");

        bool hasAnchor = IndexOfAnchor(_level) >= 0;

        EditorGUILayout.BeginHorizontal();

        using (new EditorGUI.DisabledScope(!_previewDirty && hasAnchor))
        {
            if (GUILayout.Button(hasAnchor ? "이 깊이의 앵커 고치기" : "이 깊이에 앵커 잡기"))
                SetAnchor(source);
        }

        using (new EditorGUI.DisabledScope(!_previewDirty))
        {
            if (GUILayout.Button("곡선의 값으로 되돌리기"))
            {
                Undo.RecordObject(this, "깊이 리그 — 곡선의 값으로");
                SyncPreviewToCurve();
                ApplyToStage(source);
            }
        }

        using (new EditorGUI.DisabledScope(!hasAnchor || _tuning.anchors.Count <= 1))
        {
            if (GUILayout.Button("이 깊이의 앵커 지우기"))
                RemoveAnchor(source);
        }

        EditorGUILayout.EndHorizontal();

        if (_previewDirty)
            EditorGUILayout.HelpBox("밀어 본 값은 아직 곡선에 없다 — 앵커를 잡아야 남는다.", MessageType.None);
    }

    private void SetAnchor(IDepthRigSource source)
    {
        Undo.RecordObjects(new Object[] { _tuning, this }, "깊이 리그 — 앵커 잡기");

        CharacterDepthAnchor anchor = new(_level, _scale, _y);
        int index = IndexOfAnchor(_level);

        if (index >= 0)
            _tuning.anchors[index] = anchor;
        else
            _tuning.anchors.Add(anchor);

        // 표가 깊이 순으로 읽히게 — 곡선은 차례와 상관없이 깊이 순으로 읽는다.
        _tuning.anchors.Sort((a, b) => a.depth.CompareTo(b.depth));

        CommitTuning();
        _previewDirty = false;

        ApplyToStage(source);
    }

    private void RemoveAnchor(IDepthRigSource source)
    {
        int index = IndexOfAnchor(_level);

        if (index < 0 || _tuning.anchors.Count <= 1)
            return;

        Undo.RecordObjects(new Object[] { _tuning, this }, "깊이 리그 — 앵커 지우기");

        _tuning.anchors.RemoveAt(index);
        CommitTuning();

        SyncPreviewToCurve();
        ApplyToStage(source);
    }

    private void CommitTuning()
    {
        _tuning.Invalidate();
        EditorUtility.SetDirty(_tuning);
    }

    private int IndexOfAnchor(float level)
    {
        for (int i = 0; i < _tuning.anchors.Count; i++)
        {
            if (Mathf.Abs(_tuning.anchors[i].depth - level) <= SameDepthEpsilon)
                return i;
        }

        return -1;
    }

    // ── 3. 앵커 표와 곡선의 모양 ─────────────────────────────────────

    private void DrawAnchorTable(IDepthRigSource source)
    {
        EditorGUILayout.LabelField("앵커", EditorStyles.boldLabel);

        for (int i = 0; i < _tuning.anchors.Count; i++)
        {
            CharacterDepthAnchor anchor = _tuning.anchors[i];
            bool here = Mathf.Abs(anchor.depth - _level) <= SameDepthEpsilon;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{(here ? "▶ " : "   ")}깊이 {anchor.depth:0.##}{MarkOf(anchor.depth)}", GUILayout.Width(140f));
            EditorGUILayout.LabelField($"배율 {anchor.scale:0.###}", GUILayout.Width(90f));
            EditorGUILayout.LabelField($"Y {anchor.y:0.#}", GUILayout.Width(90f));

            if (GUILayout.Button("여기로", EditorStyles.miniButton, GUILayout.Width(60f)))
                GoToLevel(source, anchor.depth, "앵커로 가기");

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.HelpBox(
            "앵커 사이는 값만으로 부드럽게 이어진다(접선 없음). 고친 앵커는 에셋에 바로 남는다(재생을 멈춰도). " +
            "툴 · 폴드가 같은 값을 보게 덤프를 다시 낸다 — Ked/U12/Export Presentation Tuning Dump.",
            MessageType.None);
    }

    // 곡선의 모양 — 보기만 한다(고치는 것은 앵커다). 유니티의 곡선 칸에 표본을 찍어 그린다.
    private void DrawCurveShape()
    {
        EditorGUILayout.LabelField("곡선의 모양 (가로 = 깊이 0 ~ 24)", EditorStyles.boldLabel);

        Keyframe[] scaleKeys = new Keyframe[CurveSamples];
        Keyframe[] yKeys = new Keyframe[CurveSamples];

        for (int i = 0; i < CurveSamples; i++)
        {
            float level = SliderMin + (SliderMax - SliderMin) * i / (CurveSamples - 1);
            CharacterDepthPresetValue value = _tuning.ResolveLevel(level);

            scaleKeys[i] = new Keyframe(level, value.depthScale);
            yKeys[i] = new Keyframe(level, value.depthY.y);
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.CurveField("배율", Linear(scaleKeys), GUILayout.Height(50f));
            EditorGUILayout.CurveField("Y", Linear(yKeys), GUILayout.Height(50f));
        }
    }

    private static AnimationCurve Linear(Keyframe[] keys)
    {
        AnimationCurve curve = new(keys);

        for (int i = 0; i < keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        }

        return curve;
    }

    private static string MarkOf(float level)
    {
        foreach ((string label, float mark) in Marks)
        {
            if (Mathf.Abs(mark - level) <= SameDepthEpsilon)
                return $" ({label})";
        }

        return string.Empty;
    }

    // ── 화면에 얹기 ──────────────────────────────────────────────────

    private void SyncPreviewToCurve()
    {
        CharacterDepthPresetValue value = _tuning.ResolveLevel(_level);

        _scale = value.depthScale;
        _y = value.depthY.y;
        _previewDirty = false;
    }

    // 창의 값을 무대에 그대로 얹는다 — 고른 슬롯은 창의 깊이로, 밀어 본 값이 있으면 그 값으로.
    // 앵커가 바뀌었으면(잡기 · 지우기 · 그 되돌리기) 서 있는 다른 인물도 제 깊이로 다시 세운다. 슬라이더만 밀 때는 다른 슬롯을 건드리지 않는다.
    private void ApplyToStage(IDepthRigSource source)
    {
        if (!IsLive(source) || _tuning == null)
            return;

        int anchorsHash = HashOfAnchors();
        bool curveChanged = anchorsHash != _appliedAnchorsHash;
        _appliedAnchorsHash = anchorsHash;

        CollectActorRigs(source);

        for (int i = 0; i < _rigs.Count; i++)
        {
            CharacterRigRefs rig = _rigs[i].Value;
            bool selected = _rigs[i].Key == _slotKey;

            if (!selected && !curveChanged)
                continue;

            source.DepthRigSystem.Snap(rig, selected ? _level : source.DepthRigSystem.IntentOf(rig));

            if (selected && _previewDirty)
            {
                rig.CharacterPortrait_DepthOffset.anchoredPosition = new Vector2(0f, _y);
                rig.CharacterPortrait_DepthScale.localScale = new Vector3(_scale, _scale, 1f);
            }
        }
    }

    private int HashOfAnchors()
    {
        int hash = 17;

        for (int i = 0; i < _tuning.anchors.Count; i++)
        {
            CharacterDepthAnchor anchor = _tuning.anchors[i];
            hash = hash * 31 + anchor.depth.GetHashCode();
            hash = hash * 31 + anchor.scale.GetHashCode();
            hash = hash * 31 + anchor.y.GetHashCode();
        }

        return hash;
    }

    // 크기를 깊이에 맡기는 슬롯만 — 배경 · 컷인 판 · 팝업 그림은 그려진 크기 그대로 선다.
    private void CollectActorRigs(IDepthRigSource source)
    {
        _rigs.Clear();
        source.DepthRigStage.characterRigs.CollectAliveRigEntries(_rigs);
        _rigs.RemoveAll(pair => !pair.Value.DepthDrivesSize);
        _rigs.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
    }

    private static bool IsLive(IDepthRigSource source)
        => Application.isPlaying && source?.DepthRigStage != null && source.DepthRigSystem != null;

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
