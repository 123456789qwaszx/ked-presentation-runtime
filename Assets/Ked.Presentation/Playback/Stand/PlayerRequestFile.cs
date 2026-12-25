using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// .ked/player-request.json. TemplateLaunch.Accept checks capabilities and consumes the request.
public sealed class PlayerRequestFile
{
    public string PreviewLine;
    public string StudioRequest;
    public string KedLaunch;
    public long? AtUs;
    public StandRequest Stand;
    public const string TimeArgument = "--at-us";

    public static bool TryReadTimeArgument(string[] args, out long? timeUs)
    {
        timeUs = null;
        int index = Array.IndexOf(args, TimeArgument);
        if (index < 0)
            return true;
        if (index + 1 >= args.Length || Array.LastIndexOf(args, TimeArgument) != index ||
            !TryMicroseconds(args[index + 1], out long us))
            return false;
        timeUs = us;
        return true;
    }

    private static bool TryMicroseconds(string text, out long us) =>
        long.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out us)
        && us >= 0 && text.All(c => c >= '0' && c <= '9');

    public static bool TryRead(string json, out PlayerRequestFile request, out string problem)
    {
        request = null;
        try
        {
            var obj = JObject.Parse(json ?? "", new JsonLoadSettings {
                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (obj.Properties().Any(p => p.Name is not ("studioRequest" or "kedLaunch" or "previewLine" or "atUs" or "stand")))
                throw new JsonException("알 수 없는 요청 필드");
            var value = new PlayerRequestFile {
                StudioRequest = ScriptIndex.Text(obj,"studioRequest"),
                KedLaunch = ScriptIndex.Text(obj,"kedLaunch")
            };
            if (obj["previewLine"] != null) value.PreviewLine = ScriptIndex.Text(obj,"previewLine");
            if (obj["atUs"] is JToken time)
            {
                if (time.Type != JTokenType.Integer || !TryMicroseconds(time.ToString(Formatting.None), out long us))
                    throw new JsonException("atUs");
                value.AtUs = us;
            }
            if (obj["stand"] != null)
            {
                if (obj["stand"] is not JObject stand) throw new JsonException("stand");
                value.Stand = new StandRequest {
                    Figure = Figure(stand, true),
                    Background = stand["background"] == null ? null : ScriptIndex.Text(stand,"background"),
                    Beside = stand["beside"] == null ? null : Figure(stand["beside"] as JObject, false)
                };
            }
            if (!TemplateLaunch.Id(value.StudioRequest) || value.KedLaunch is "studioHome" or "distributionHome" ||
                !TemplateLaunch.Valid(value.KedLaunch, value.PreviewLine, value.AtUs, value.Stand))
                throw new JsonException("요청 ID 또는 실행 인수");
            request = value;
            problem = null;
            return true;
        }
        catch (Exception e) when (e is JsonException || e is System.IO.InvalidDataException)
        {
            problem = "player-request.json: " + e.Message;
            return false;
        }
    }

    private static StandFigure Figure(JObject obj, bool main)
    {
        if (obj == null || obj.Properties().Any(p => p.Name is not ("character" or "outfit" or "expression") &&
            !(main && p.Name is "beside" or "background"))) throw new JsonException("stand figure");
        return new StandFigure {
            Character = ScriptIndex.Text(obj,"character"),
            Outfit = obj["outfit"] == null ? null : ScriptIndex.Text(obj,"outfit"),
            Expression = obj["expression"] == null ? null : ScriptIndex.Text(obj,"expression")
        };
    }
}
