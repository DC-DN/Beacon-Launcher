using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class ModOrder
{
    internal static IEnumerable<string> SteamLibraries()
    {
        string steam = Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",""));
        if (string.IsNullOrWhiteSpace(steam)) yield break;
        steam = steam.Replace('/','\\');
        yield return steam;
        string libraryFile = Path.Combine(steam,"steamapps","libraryfolders.vdf");
        if (!File.Exists(libraryFile)) yield break;
        foreach (Match entry in Regex.Matches(File.ReadAllText(libraryFile),@"""path""\s*""([^""]+)""",RegexOptions.IgnoreCase))
            yield return entry.Groups[1].Value.Replace(@"\\",@"\");
    }

    static Dictionary<string,string> Fields(IEnumerable<string> lines)
    {
        var fields = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines)
        {
            var match = Regex.Match(line,@"^\s*([\w]+)\s*=\s*(.*)$");
            if (match.Success) fields[match.Groups[1].Value] = match.Groups[2].Value.Trim();
        }
        return fields;
    }

    internal static Dictionary<string,Dictionary<string,string>> ReadMetadata(IEnumerable<string> modRoots,Version gameVersion)
    {
        var result = new Dictionary<string,Dictionary<string,string>>(StringComparer.Ordinal);
        foreach (string root in modRoots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        foreach (string directory in Directory.EnumerateDirectories(root))
        {
            var files = new List<string> { Path.Combine(directory,"mod.info") };
            if (gameVersion.Major >= 42)
            {
                files.Add(Path.Combine(directory,"common","mod.info"));
                string versionFile = Directory.EnumerateDirectories(directory)
                    .Select(path => new { Path = path, Version = ParseVersion(Path.GetFileName(path)) })
                    .Where(v => v.Version != null && v.Version.Major == gameVersion.Major && v.Version <= gameVersion)
                    .OrderByDescending(v => v.Version).Select(v => Path.Combine(v.Path,"mod.info")).FirstOrDefault(File.Exists);
                if (versionFile != null) files.Add(versionFile);
            }
            var fields = Fields(files.Where(File.Exists).SelectMany(File.ReadLines));
            string id;
            if (fields.TryGetValue("id",out id) && id.Length > 0 && !result.ContainsKey(id)) result.Add(id,fields);
        }
        return result;
    }

    static Version ParseVersion(string text)
    {
        if (!Regex.IsMatch(text,@"^\d+(?:\.\d+){0,3}$")) return null;
        Version version;
        return Version.TryParse(text.Contains(".") ? text : text+".0",out version) ? version : null;
    }

    internal static Version GameVersion(string logPath,bool legacy)
    {
        if (legacy) return new Version(41,0);
        if (File.Exists(logPath))
        {
            using (var stream = new FileStream(logPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                var match = Regex.Match(reader.ReadToEnd(),@"\bversion=(42(?:\.\d+){1,3})\b");
                if (match.Success) return Version.Parse(match.Groups[1].Value);
            }
        }
        return new Version(42,0);
    }

    internal static void AddOverrides(Dictionary<string,Dictionary<string,string>> metadata,string rules)
    {
        foreach (Match section in Regex.Matches(rules,@"(?ms)^\s*\[([^\]\r\n]+)\][^\r\n]*\r?\n(.*?)(?=^[ \t]*\[|\z)"))
        {
            string id = section.Groups[1].Value.Trim();
            Dictionary<string,string> fields;
            if (!metadata.TryGetValue(id,out fields)) metadata[id] = fields = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in Fields(Regex.Split(section.Groups[2].Value,@"\r?\n"))) fields[pair.Key] = pair.Value;
        }
    }

    static IEnumerable<string> Ids(Dictionary<string,string> fields,string key)
    {
        string value;
        return fields.TryGetValue(key,out value)
            ? value.Split(new[]{',',';'},StringSplitOptions.RemoveEmptyEntries).Select(id => id.Trim().TrimStart('\\')).Where(id => id.Length > 0)
            : Enumerable.Empty<string>();
    }

    internal static string[] Sort(string[] mods,Dictionary<string,Dictionary<string,string>> metadata,List<string> notices)
    {
        var names = mods.ToDictionary(id => id.TrimStart('\\'),id => id,StringComparer.Ordinal);
        var prerequisites = names.Keys.ToDictionary(id => id,id => new HashSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
        var first = new List<string>();
        var last = new List<string>();
        foreach (string id in names.Keys)
        {
            Dictionary<string,string> fields;
            if (!metadata.TryGetValue(id,out fields))
            {
                notices.Add(id + UiLanguage.Text(" için mod.info bulunamadı."));
                continue;
            }
            foreach (string required in Ids(fields,"require"))
                if (!names.ContainsKey(required)) notices.Add(id + UiLanguage.Text(" için eksik bağımlılık: ") + required);
            foreach (string before in Ids(fields,"require").Concat(Ids(fields,"loadAfter")).Concat(Ids(fields,"loadModAfter")).Where(names.ContainsKey))
                prerequisites[id].Add(before);
            foreach (string after in Ids(fields,"loadBefore").Concat(Ids(fields,"loadModBefore")).Where(names.ContainsKey))
                prerequisites[after].Add(id);
            foreach (string conflict in Ids(fields,"incompatible").Concat(Ids(fields,"incompatibleMods")).Distinct().Where(names.ContainsKey))
                notices.Add(id + UiLanguage.Text(" ile uyumsuz olarak işaretlendi: ") + conflict);
            string placement;
            if (fields.TryGetValue("loadFirst",out placement) && placement.Equals("on",StringComparison.OrdinalIgnoreCase)) first.Add(id);
            if (fields.TryGetValue("loadLast",out placement) && placement.Equals("on",StringComparison.OrdinalIgnoreCase)) last.Add(id);
        }
        foreach (string id in names.Keys.Where(id => !first.Contains(id))) prerequisites[id].UnionWith(first);
        foreach (string id in last) prerequisites[id].UnionWith(names.Keys.Where(other => !last.Contains(other)));

        var sorted = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        Action<string> visit = null;
        visit = id => {
            if (visited.Contains(id)) return;
            int cycle = path.IndexOf(id);
            if (cycle >= 0) throw new InvalidOperationException(UiLanguage.Text("Çakışan sıralama kuralları: ") + string.Join(" → ",path.Skip(cycle).Concat(new[]{id})));
            path.Add(id);
            foreach (string prerequisite in mods.Select(mod => mod.TrimStart('\\')).Where(prerequisites[id].Contains)) visit(prerequisite);
            path.RemoveAt(path.Count - 1);
            visited.Add(id);
            sorted.Add(names[id]);
        };
        foreach (string id in mods.Select(mod => mod.TrimStart('\\'))) visit(id);
        return sorted.ToArray();
    }
}

