using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

static class SandboxDocument
{
    internal sealed class Setting
    {
        public string Key, Group, Literal, Description;
        public int Offset;
        public readonly Dictionary<string,string> Choices = new Dictionary<string,string>();
    }
    const string Number = @"[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?";
    const string LuaString = @"""(?:\\.|[^""\\\r\n])*""|'(?:\\.|[^'\\\r\n])*'";
    const string Scalar = "(?:true|false|" + Number + "|" + LuaString + ")";
    static readonly Regex Entry = new Regex(@"^[ \t]*(?<key>[A-Za-z_][A-Za-z_0-9]*)[ \t]*=[ \t]*(?<value>" + Scalar + @")[ \t]*,?[ \t]*(?:--.*)?$");
    static readonly Regex Table = new Regex(@"^[ \t]*(?<key>[A-Za-z_][A-Za-z_0-9]*)[ \t]*=[ \t]*\{[ \t]*(?:--.*)?$");

    internal static List<Setting> Read(string source)
    {
        var settings = new List<Setting>();
        var groups = new List<string>();
        var comments = new List<string>();
        bool started = false;
        foreach (Match line in Regex.Matches(source,@"[^\r\n]+"))
        {
            string text = line.Value;
            if (Regex.IsMatch(text,@"(?:^\s*--\s*|=\s*)\[=*\["))
                return new List<Setting>();
            if (text.TrimStart().StartsWith("--",StringComparison.Ordinal))
            {
                comments.Add(text.TrimStart().Substring(2).Trim());
                continue;
            }
            Match table = Table.Match(text);
            if (table.Success)
            {
                string key = table.Groups["key"].Value;
                if (!started && key == "SandboxVars") started = true;
                if (started) groups.Add(key);
            }
            else if (started && Regex.IsMatch(text,@"^[ \t]*\}[ \t]*,?[ \t]*(?:--.*)?$"))
            {
                groups.RemoveAt(groups.Count - 1);
                if (groups.Count == 0) return settings;
            }
            else if (started && groups.Count > 0)
            {
                Match entry = Entry.Match(text);
                if (entry.Success)
                {
                    string key = entry.Groups["key"].Value;
                    var value = entry.Groups["value"];
                    if (groups.Count > 1 || key != "VERSION")
                    {
                        var setting = new Setting { Key = key, Group = groups.Count == 1 ? "Genel" : string.Join(" / ",groups.Skip(1)),
                            Literal = value.Value, Offset = line.Index + value.Index };
                        var description = new List<string>();
                        foreach (string comment in comments)
                        {
                            Match choice = Regex.Match(comment,@"^(\d+)\s*=\s*(.+)$");
                            if (choice.Success) setting.Choices[choice.Groups[1].Value] = choice.Groups[2].Value;
                            else description.Add(comment);
                        }
                        setting.Description = string.Join(" ",description);
                        settings.Add(setting);
                    }
                }
                else if (text.Trim().Length > 0)
                {
                    // Fall back to raw editing for Lua expressions or unsupported table syntax.
                    return new List<Setting>();
                }
            }
            comments.Clear();
        }
        return new List<Setting>();
    }

    internal static bool ValidEdit(Setting setting,string literal)
    {
        if (setting.Literal == "true" || setting.Literal == "false") return literal == "true" || literal == "false";
        if (setting.Literal.StartsWith("'") || setting.Literal.StartsWith("\""))
            return Regex.IsMatch(literal,"\\A(?:\"(?:\\\\.|[^\"\\\\\\r\\n])*\"|'(?:\\\\.|[^'\\\\\\r\\n])*')\\z");
        return Regex.IsMatch(literal,@"\A" + Number + @"\z");
    }

    internal static string Apply(string source,Dictionary<Setting,string> changes)
    {
        var edited = new System.Text.StringBuilder(source);
        foreach (var change in changes.OrderByDescending(pair => pair.Key.Offset))
        {
            if (!ValidEdit(change.Key,change.Value))
                throw new InvalidOperationException(change.Key.Key + UiLanguage.Text(" için geçerli bir Lua değeri gir."));
            edited.Remove(change.Key.Offset,change.Key.Literal.Length).Insert(change.Key.Offset,change.Value);
        }
        return edited.ToString();
    }
}


