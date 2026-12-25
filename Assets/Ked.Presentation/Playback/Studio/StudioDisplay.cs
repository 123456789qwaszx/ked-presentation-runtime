using System;
using Newtonsoft.Json.Linq;

// Unity 주 스레드 전용. 같은 ID로 분기를 돌아와도 대기 중인 화면 객체가 다르면 새 표시다.
public sealed class StudioDisplay
{
    private readonly string _session, _project;
    private string _request, _line, _mode, _result;
    private long _revision, _edit;
    private bool _editable;
    private readonly int _pid;
    internal long Revision => _revision;
    internal long Edit => _edit;
    internal long ReportChange { get; private set; }
    private readonly bool _replaceText;
    public bool HasLine => _current != null && _mode is "play" or "previewLine" or "previewStart" or "seek";
    private JObject _scene, _design;
    private long _sequence;

    // Unity에서 값을 모두 복사한 뒤 발행한다. 송신 스레드와 공유된 표본은 다시 수정하지 않는다.
    public void Report(JObject scene, JObject design = null)
    {
        if (!HasLine) scene = null;
        if (scene != null) scene["sequence"] = _sequence;
        if (!JToken.DeepEquals(_scene, scene))
        {
            if (scene != null) scene["sequence"] = ++_sequence;
            _scene = (JObject)scene?.DeepClone();
            ReportChange++;
        }
        if (!JToken.DeepEquals(_design, design))
        {
            _design = (JObject)design?.DeepClone();
            ReportChange++;
        }
    }
    private object _current, _previous;

    internal StudioDisplay(string session, string project, string request, int pid, bool replaceText)
    {
        _pid = pid;
        _replaceText = replaceText;
        _session = session;
        _project = project;
        Begin(request);
    }

    public void Begin(string request)
    {
        _request = TemplateLaunch.Id(request) ? request : null;
        if (_current != null) _previous = _current;
        Set(null, null, "idle", false);
    }

    public void Reject() => Set(null, null, "error", false);

    public void Surface(string mode)
    {
        if (_mode == "error" || _mode == mode) return;
        if (mode != "home" && mode != "stand" && mode != "idle") throw new ArgumentException(nameof(mode));
        Set(null, null, mode, false);
    }

    public void Observe(object display, string line, string mode, bool editable)
    {
        if (_request == null || _mode == "error") return;
        if (display == null || ReferenceEquals(display, _previous) ||
            string.IsNullOrEmpty(line) || !line.StartsWith("line:", StringComparison.Ordinal) || line.Length <= 5)
        {
            if (_current != null || _mode != "idle") Set(null, null, "idle", false);
            return;
        }
        if (mode is not ("play" or "previewLine" or "previewStart" or "seek")) throw new ArgumentException(nameof(mode));
        editable = editable && _replaceText && mode != "seek";
        if (ReferenceEquals(display, _current) && line == _line && mode == _mode &&
            editable == _editable) return;
        _previous = null;
        Set(display, line, mode, editable);
    }

    private void Set(object display, string line, string mode, bool editable)
    {
        _scene = null;
        _design = null;
        _current = display;
        _line = line;
        _mode = mode;
        _editable = editable;
        _revision++;
        _edit = 0;
        _result = null;
    }

    // 표시가 끝난 본문의 교체만 허용한다. 태그·앵커·줄바꿈을 해석하거나 대본을 다시 실행하지 않는다.
    internal void Apply(JObject packet, Func<string, bool> replace)
    {
        if (_current == null || !_editable || !Matches(Snapshot(), packet, false) ||
            packet.Count != 10 || packet["text"] == null || !JToken.DeepEquals(packet["edit"], new JValue(_edit + 1))) return;

        _edit++;
        _result = "rejected";
        string body = packet["text"]?.Type == JTokenType.String ? (string)packet["text"] : null;
        if (string.IsNullOrWhiteSpace(body) || body.Length > 400 || body.IndexOfAny(new[] { '<', '>', '{', '}', '#', '\\' }) >= 0)
            return;
        foreach (char c in body) if (char.IsControl(c)) return;
        if (replace(body)) _result = "applied";
    }

    private static readonly string[] Identity = { "version", "session", "projectId", "request", "pid", "revision", "mode", "line" };

    private static bool Matches(JObject pending, JObject reply, bool consumed)
    {
        if (consumed || pending == null || reply == null || pending["request"]?.Type != JTokenType.String ||
            !JToken.DeepEquals(pending["version"], new JValue(2))) return false;
        foreach (string key in Identity)
            if (pending[key] == null || !JToken.DeepEquals(pending[key], reply[key])) return false;
        return true;
    }

    public static bool TryConsume(JObject pending, JObject reply, ref bool consumed)
    {
        if (!Matches(pending, reply, consumed) || reply["editable"]?.Type != JTokenType.Boolean) return false;
        foreach (var field in reply.Properties())
            if (Array.IndexOf(Identity, field.Name) < 0 && field.Name is not ("editable" or "edit" or "result" or "scene" or "design"))
                return false;
        consumed = true;
        return true;
    }

    internal JObject Snapshot()
    {
        var message = JObject.FromObject(new
        {
            version = 2, session = _session, projectId = _project, request = _request, pid = _pid, revision = _revision,
            line = _line, mode = _mode, editable = _editable, edit = _edit, result = _result
        });
        if (_scene != null) message["scene"] = _scene.DeepClone();
        if (_design != null) message["design"] = _design.DeepClone();
        return message;
    }
}
