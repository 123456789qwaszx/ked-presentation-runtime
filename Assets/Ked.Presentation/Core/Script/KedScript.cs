using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Ked.Presentation.Core
{
    /// <summary>Compiled rows refer to the old Player protocol. Source rows include @ headers.</summary>
    public sealed class KedDocument
    {
        private readonly List<int> rows;
        private readonly int[] source;
        private readonly Dictionary<int,int> heads;
        public string Program { get; }
        public IReadOnlyList<string> Errors { get; }
        public bool IsKed { get; }
        public string RequireProgram()
        {
            if (Errors.Count != 0) throw new FormatException(Errors[0]);
            return Program;
        }
        public int SourceRow(int row) => row > 0 && row <= rows.Count ? rows[row-1] : row;
        public int ProgramRow(int row) => row > 0 && row <= source.Length ? Math.Min(source[row-1],rows.Count) : row;
        public int Header(int row) => heads.TryGetValue(row,out int head) ? head : 0;
        // Keep source line numbers in game diagnostics, including separate @ headings.
        public string[] ReaderLines()
        {
            string[] compact = Program.Replace("\r\n","\n").Split('\n');
            var expanded = new string[source.Length];
            Array.Fill(expanded,string.Empty);
            for (int i = 0; i < rows.Count; i++) expanded[rows[i]-1] = compact[i];
            return expanded;
        }
        internal KedDocument(string text,List<string> errors,List<int> rows,int[] source,Dictionary<int,int> heads,bool ked)
        {
            Program = text;
            Errors = errors;
            this.rows = rows;
            this.source = source;
            this.heads = heads;
            IsKed = ked;
        }
    }

    public static class KedScript
    {
        private static readonly Regex Wire = new(@"^<<\s*(at|gap)\s+(\S+)\s+(.+?)\s*>>$");
        private static readonly Regex Marker = new(@"\[beat=([a-z0-9]+)/\]");
        private static readonly Regex Pin = new(@"\[@([a-z0-9]+)\]");
        private static readonly Regex Header = new(@"^@([a-z0-9]+)(?:\s+(.+))?$");
        private static readonly Regex Signs = new(@"(?m)^[ \t]*(?:@[a-z0-9]+(?:\s|$)|!(?:surface\.(?:layout|reset)|if|endif|detour)(?:\s|$))|\[@[a-z0-9]+\]");
        public static bool IsSource(string text) => text != null && Signs.IsMatch(text);
        public static string Compile(string text) => IsSource(text) ? Read(text).RequireProgram() : text;

        private static string Body(string raw,out string indent,out string tail)
        {
            string prefix = YarnCommandTextExtractor.StripComment(raw);
            indent = prefix.Substring(0,prefix.Length-prefix.TrimStart().Length);
            string body = prefix.Trim();
            tail = raw.Substring(indent.Length+body.Length);
            return body;
        }

        private static string Eol(string text) => text.Contains("\r\n") ? "\r\n" : "\n";
        private static string[] Lines(string text) => text.Replace("\r\n","\n").Split('\n');
        private static int First(string line) => YarnCommandTextExtractor.CharacterPrefixLength(
            YarnCommandTextExtractor.StripTags(line,out _));

        // Group only adjacent commands. Never sort, even across two occurrences of one beat.
        public static string Format(string text)
        {
            var output = new List<string>();
            string group = null;
            bool before = false;
            foreach (string raw in Lines(text))
            {
                string body = Body(raw,out string indent,out string tail);
                Match m = Wire.Match(body);
                if (m.Success)
                {
                    string beat = m.Groups[2].Value;
                    string action = KedCommands.Format((m.Groups[1].Value == "gap" ? "gap " : "")+m.Groups[3].Value);
                    if (action != null)
                    {
                        string head = indent+"@"+beat;
                        if (group != head) output.Add(head);
                        group = head;
                        output.Add(indent+"    "+action+tail);
                        before |= beat == "in";
                        continue;
                    }
                }
                group = null;
                if (body.StartsWith("<<",StringComparison.Ordinal) && body.EndsWith(">>",StringComparison.Ordinal))
                {
                    string cmd = body.Substring(2,body.Length-4).Trim();
                    string op = KedCommands.Take(ref cmd);
                    string name = KedCommands.Name(op);
                    if (name != null && name.StartsWith("!",StringComparison.Ordinal))
                    {
                        output.Add(indent+KedCommands.Join(name,cmd)+tail);
                        continue;
                    }
                    output.Add(raw);
                    continue;
                }
                if (body.Length == 0) { output.Add(raw); continue; }
                if (before)
                {
                    int offset = First(body);
                    string rest = body.Substring(offset);
                    const string marker = "[beat=in/]";
                    // A silent line or several pre-beats need explicit positions and order.
                    if (rest.StartsWith(marker,StringComparison.Ordinal))
                    {
                        string after = rest.Substring(marker.Length);
                        if (after.Length > 0 && !char.IsWhiteSpace(after[0]) && after[0] != '#' && !after.StartsWith("[beat=",StringComparison.Ordinal))
                            body = body.Remove(offset,marker.Length);
                    }
                }
                output.Add(indent+Marker.Replace(body,"[@$1]")+tail);
                before = false;
            }
            return string.Join(Eol(text),output);
        }

        public static KedDocument Read(string source)
        {
            var lines = Lines(source);
            var output = new List<string>(lines.Length);
            var errors = new List<string>();
            var rows = new List<int>();
            var map = new int[lines.Length];
            var heads = new Dictionary<int,int>();
            var backgrounds = new HashSet<string>(StringComparer.Ordinal);
            var pins = new Dictionary<string,int>(StringComparer.Ordinal);
            string block = null, baseIndent = "";
            int head = 0, members = 0;
            bool before = false;
            int pending = 0;
            void Close()
            {
                if (block != null && members == 0) errors.Add($"{head}행 · @{block} 아래에 명령을 들여쓰세요.");
                block = null;
                members = 0;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                string body = Body(raw,out string indent,out string tail);
                map[i] = output.Count+1;
                void Add(string line) { rows.Add(i+1); output.Add(line); }
                if (body.Length == 0) { Add(raw); continue; }
                var match = Header.Match(body);
                // Director indents the dialogue inside an if even when its cues are flush left.
                bool nested = block != null && indent.Length > baseIndent.Length && !match.Success &&
                    !body.Contains("#line:") && !body.StartsWith("<<",StringComparison.Ordinal) &&
                    !body.StartsWith("!",StringComparison.Ordinal) && First(body) == 0;
                if (!nested) Close();
                if (match.Success || nested)
                {
                    string beat;
                    string action;
                    if (nested)
                    {
                        beat = block;
                        action = body;
                        members++;
                        heads[i+1] = head;
                    }
                    else
                    {
                        beat = match.Groups[1].Value;
                        baseIndent = indent;
                        if (!match.Groups[2].Success)
                        {
                            head = i+1;
                            block = beat;
                            if (tail.Trim().Length != 0) Add(indent+tail.TrimStart());
                            continue;
                        }
                        action = match.Groups[2].Value;
                    }
                    try
                    {
                        if (action.Contains("<<") || action.Contains(">>"))
                            throw new FormatException("명령은 한 줄에 하나씩 적으세요.");
                        string rest = action;
                        string verb = KedCommands.Take(ref rest);
                        string cmd;
                        if (verb == "gap")
                        {
                            if (!DurationToken.TryParseSeconds(rest,out _)) throw new FormatException("gap 뒤에 12fr 또는 0.4s처럼 시간을 적으세요.");
                            cmd = "gap "+beat+" "+rest;
                        }
                        else cmd = "at "+beat+" "+KedCommands.Compile(action,backgrounds);
                        Add(baseIndent+"<<"+cmd+">>"+tail);
                        before |= beat == "in";
                        if (beat != "in" && beat != "start" && beat != "end") pins[beat] = i+1;
                        pending = i+1;
                    }
                    catch (FormatException error)
                    {
                        errors.Add($"{i+1}행 · {error.Message}");
                        Add("");
                    }
                    continue;
                }
                string args = body;
                string name = KedCommands.Take(ref args);
                if (KedCommands.Immediate.TryGetValue(name,out string wire))
                {
                    if (pending > 0 && !wire.StartsWith("surface_",StringComparison.Ordinal))
                        errors.Add($"{pending}행 · 분기 앞에서 비트를 끝낼 대사가 필요합니다.");
                    Add(indent+"<<"+KedCommands.Join(wire,args)+">>"+tail);
                    continue;
                }
                if (body.StartsWith("<<",StringComparison.Ordinal)) { Add(raw); continue; }
                if (body == "===" || body == "---" || body.StartsWith("title:",StringComparison.Ordinal))
                {
                    if (pending > 0) errors.Add($"{pending}행 · 연출 뒤에 대사가 필요합니다.");
                    before = false;
                    pending = 0;
                    pins.Clear();
                    Add(raw);
                    continue;
                }
                if (body[0] == '@' && !body.Contains("#line:"))
                    errors.Add($"{i+1}행 · 비트 이름에는 영문 소문자와 숫자를 쓰세요.");
                string dialogue = YarnCommandTextExtractor.StripTags(body,out _);
                if (dialogue.Contains("[@"))
                {
                    var found = new HashSet<string>(StringComparer.Ordinal);
                    foreach (Match pin in Pin.Matches(dialogue))
                    {
                        string key = pin.Groups[1].Value;
                        if (!LineBeatSchedule.IsValidBeatName(key) || !found.Add(key))
                            errors.Add($"{i+1}행 · 중복되거나 예약된 비트 · @{key}");
                    }
                    if (Pin.Replace(dialogue,"").Contains("[@")) errors.Add($"{i+1}행 · 비트는 [@a]처럼 적으세요.");
                }
                body = Pin.Replace(body,"[beat=$1/]");
                foreach (var pin in pins)
                    if (!body.Contains("[beat="+pin.Key+"/]")) errors.Add($"{pin.Value}행 · 대사에 [@{pin.Key}] 표지가 없습니다.");
                pins.Clear();
                if (before && !body.Contains("[beat=in/]"))
                    body = body.Insert(First(body),"[beat=in/]");
                Add(indent+body+tail);
                before = false;
                pending = 0;
            }
            Close();
            if (pending > 0) errors.Add($"{pending}행 · 연출 뒤에 대사가 필요합니다.");
            return new KedDocument(string.Join(Eol(source),output),errors,rows,map,heads,IsSource(source));
        }
    }
}
