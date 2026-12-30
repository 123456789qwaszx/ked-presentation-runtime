using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Ked.Presentation.Core
{
    // The wire names remain the contract with already built Players. Each visible action
    // has one spelling. The slot, if any, is the first wire argument.
    public static class KedCommands
    {
        private static readonly Dictionary<string, string> Methods = new(StringComparer.Ordinal)
        {
            ["slot"] = "slot",
            ["cast"] = "cast",
            ["spawn"] = "bg_spawn",
            ["pose"] = "pose",
            ["face"] = "face",
            ["face_swap"] = "face_swap",
            ["motion"] = "motion",
            ["emoji"] = "emoji",
            ["emoji_off"] = "emoji_off",
            ["offset"] = "char_move_to",
            ["scale"] = "char_scale_to",
            ["rotate"] = "char_rotate_to",
            ["place"] = "place",
            ["left"] = "left",
            ["right"] = "right",
            ["up"] = "up",
            ["down"] = "down",
            ["move_reset"] = "move_reset",
            ["rotate_by"] = "rotate_by",
            ["rotate_reset"] = "rotate_reset",
            ["fade"] = "fade",
            ["focus_move"] = "focus_move",
            ["focus_rotate"] = "focus_rotate",
            ["focus_scale"] = "focus_scale",
            ["focus_reset"] = "focus_reset",
            ["depth"] = "depth",
            ["mirror"] = "mirror",
            ["visual"] = "char_visual",
            ["visual_clear"] = "char_visual_clear",
            ["sprite"] = "bg_sprite",
            ["move"] = "bg_move",
            ["insert_open"] = "insert_open",
            ["insert_close"] = "insert_close",
            ["dim"] = "dim",
            ["cutin_open"] = "cutin_open",
            ["cutin_close"] = "cutin_close",
            ["cutin_panel"] = "cutin_panel",
            ["bigcard_open"] = "bigcard_open",
            ["bigcard_close"] = "bigcard_close",
            ["popup"] = "popup",
            ["popup_close"] = "popup_close",
        };

        private static readonly Dictionary<string, string> Global = new(StringComparer.Ordinal)
        {
            ["pause"] = "pause",
            ["actor"] = "actor",
            ["portrait.open"] = "portrait",
            ["portrait.close"] = "portrait_close",
            ["camera.zoom"] = "shot_zoom",
            ["camera.pan"] = "shot_pan",
            ["camera.focus"] = "shot_focus",
            ["camera.track"] = "shot_track",
            ["camera.dolly"] = "shot_dolly",
            ["camera.roll"] = "shot_roll",
            ["camera.reset"] = "shot_reset",
            ["camera.reset_all"] = "shot_reset_all",
            ["camera.shake"] = "shot_shake",
            ["stage.mask"] = "stage_mask",
            ["stage.mask_reset"] = "stage_mask_reset",
            ["stage.dim"] = "stage_dim",
            ["stage.dim_reset"] = "stage_dim_reset",
            ["screen.cover"] = "screen_cover",
            ["screen.cover_clear"] = "screen_cover_clear",
            ["screen.bars"] = "screen_bars",
            ["screen.bars_clear"] = "screen_bars_clear",
            ["screen.flash"] = "screen_flash",
            ["screen.flash_clear"] = "screen_flash_clear",
            ["screen.vignette"] = "screen_vignette",
            ["screen.vignette_clear"] = "screen_vignette_clear",
            ["screen.noise"] = "screen_noise",
            ["screen.noise_clear"] = "screen_noise_clear",
            ["bgm"] = "bgm",
            ["stop_bgm"] = "stop_bgm",
            ["sfx"] = "sfx",
            ["stop_all_sfx"] = "stop_all_sfx",
            ["voice"] = "voice",
            ["stop_voice"] = "stop_voice",
        };

        public static readonly IReadOnlyDictionary<string, string> Immediate = new Dictionary<string, string>
        {
            ["!surface.layout"] = "surface_layout", ["!surface.reset"] = "surface_reset",
            ["!if"] = "if", ["!endif"] = "endif", ["!detour"] = "detour"
        };

        private static readonly Dictionary<string,string> Names = Reverse();

        private static Dictionary<string,string> Reverse()
        {
            var names = new Dictionary<string,string>(StringComparer.Ordinal);
            foreach (var p in Global) names.Add(p.Value,p.Key);
            foreach (var p in Methods) names.Add(p.Value,"."+p.Key);
            foreach (var p in Immediate) names.Add(p.Value,p.Key);
            return names;
        }

        public static string Name(string wireName)
        {
            if (wireName == "bg_scale") return ".scale";
            if (wireName == "fade_in" || wireName == "fade_out" ||
                wireName == "bg_fade_in" || wireName == "bg_fade_out") return ".fade";
            if (wireName.StartsWith("char_visual_",StringComparison.Ordinal) && wireName != "char_visual_clear") return ".visual";
            return Names.TryGetValue(wireName,out string name) ? name : null;
        }

        internal static string Take(ref string value)
        {
            int end = 0;
            while (end < value.Length && !char.IsWhiteSpace(value[end])) end++;
            string token = value.Substring(0,end);
            value = value.Substring(end).TrimStart();
            return token;
        }

        internal static string Join(string a,string b) => b.Length == 0 ? a : a + " " + b;

        private static bool Number(string text,out decimal value)
            => decimal.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value);

        private static string Print(decimal value) => value.ToString("0.############################",CultureInfo.InvariantCulture);

        // Preserve old default durations even when two shorthands become one action.
        internal static string Format(string command)
        {
            string wire = Take(ref command);
            if (wire == "gap") return Join(wire,command);
            string name = Name(wire);
            if (name == null) return null;
            if (name[0] != '.') return Join(name,command);
            string target = Take(ref command);
            if (target.Length == 0 || target.Contains(" ")) return null;
            if (name == ".fade")
            {
                if (wire == "fade")
                {
                    string alpha = Take(ref command);
                    if (alpha == "") alpha = "1";
                    if (!Number(alpha,out decimal n) || n < 0 || n > 1) return null;
                    command = Join(Print(n*100)+"%",command);
                }
                else
                {
                    if (command == "") command = wire.StartsWith("bg_",StringComparison.Ordinal) ? "13fr" : "18fr";
                    command = Join(wire.EndsWith("_in",StringComparison.Ordinal) ? "100%" : "0%",command);
                }
            }
            if (name == ".visual" && wire != "char_visual")
            {
                string key = wire.Substring("char_visual_".Length);
                if (key == "focus" || key == "defocus")
                {
                    string intensity = Take(ref command);
                    command = Join(intensity == "" ? "1" : intensity,command == "" ?
                        (key == "focus" ? "13fr" : "21fr") : command);
                }
                command = Join(key,command);
            }
            return Join(target + name,command);
        }

        private static readonly Regex Target = new(@"^[^\s<>\[\]%]+$");

        internal static string Compile(string command,HashSet<string> backgrounds)
        {
            string verb = Take(ref command);
            if (Global.TryGetValue(verb,out string wire)) return Join(wire,command);
            int dot = verb.LastIndexOf('.');
            if (dot <= 0 || !Methods.TryGetValue(verb.Substring(dot+1),out wire))
                throw new FormatException("알 수 없는 연출 명령 · " + verb);
            string slot = verb.Substring(0,dot);
            if (!Target.IsMatch(slot)) throw new FormatException("잘못된 대상 · "+slot);
            if (wire == "bg_spawn" || wire == "bg_sprite") backgrounds.Add(slot);
            if (wire == "slot" || wire == "cast") backgrounds.Remove(slot);
            if (wire == "char_scale_to" && backgrounds.Contains(slot) && Regex.Split(command,@"\s+").Length <= 2)
                wire = "bg_scale";
            if (wire == "fade")
            {
                string token = Take(ref command);
                bool percent = token.EndsWith("%",StringComparison.Ordinal);
                if (!Number(percent ? token.Substring(0,token.Length-1) : token,out decimal alpha) ||
                    alpha < 0 || alpha > (percent ? 100 : 1))
                    throw new FormatException("불투명도는 0%~100%로 적으세요 · "+token);
                command = Join(Print(percent ? alpha/100 : alpha),command);
            }
            return Join(wire+" "+slot,command);
        }
    }
}
