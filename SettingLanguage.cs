using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading.Tasks;

// Display metadata only. Never translate keys, Lua literals, or saved comments.
sealed class SettingLanguage
{
    readonly Dictionary<string,string> english = new Dictionary<string,string>();
    readonly Dictionary<string,string> turkish = new Dictionary<string,string>();
    Dictionary<string,string> exact;
    KeyValuePair<string,string>[] tooltips;
    bool indexedEnglish;
    void Prepare(bool useEnglish)
    {
        if (exact != null && indexedEnglish == useEnglish) return;
        indexedEnglish = useEnglish;
        var target = useEnglish ? english : turkish;
        var other = useEnglish ? turkish : english;
        exact = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var entry in other.Where(e => target.ContainsKey(e.Key)))
        {
            string normalized = MatchText(entry.Value);
            if (!exact.ContainsKey(normalized)) exact[normalized] = target[entry.Key];
        }
        tooltips = other.Where(e => e.Key.EndsWith("_tooltip") && e.Value.Length > 12)
            .Select(e => new KeyValuePair<string,string>(e.Key,MatchText(e.Value)))
            .OrderByDescending(e => e.Value.Length).ToArray();
    }
    static string Clean(string text)
    {
        return Regex.Replace(Regex.Replace(text ?? "",@"<[^>]+>"," ").Replace(@"\n"," ").Replace("\r"," ").Replace("\n"," "),@"\s+"," ").Trim();
    }
    static string MatchText(string text)
    {
        return Clean(text).Replace("\"","").Replace("\\","").Trim();
    }
    internal void Read(string directory)
    {
        exact = null;
        ReadLanguage(Path.Combine(directory,"EN"),english);
        ReadLanguage(Path.Combine(directory,"TR"),turkish);
    }
    static void ReadLanguage(string directory,Dictionary<string,string> target)
    {
        if (!Directory.Exists(directory)) return;
        try
        {
            foreach (string file in Directory.GetFiles(directory).Where(p => Path.GetFileName(p).StartsWith("Sandbox",StringComparison.OrdinalIgnoreCase)))
            {
                string source = File.ReadAllText(file);
                if (Path.GetExtension(file).Equals(".json",StringComparison.OrdinalIgnoreCase))
                {
                    var entries = new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(source);
                    foreach (var entry in entries) target[entry.Key] = Clean(entry.Value);
                }
                else if (Path.GetExtension(file).Equals(".txt",StringComparison.OrdinalIgnoreCase))
                {
                    foreach (Match entry in Regex.Matches(source,"(?m)^\\s*(Sandbox_[\\w.]+)\\s*=\\s*\"((?:\\\\.|[^\"\\\\])*)\""))
                        target[entry.Groups[1].Value] = Clean(entry.Groups[2].Value.Replace("\\\"","\""));
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
    }
    internal void Apply(SandboxDocument.Setting setting,bool useEnglish)
    {
        Prepare(useEnglish);
        var target = useEnglish ? english : turkish;
        var other = useEnglish ? turkish : english;
        string key = "Sandbox_" + setting.Key;
        if (setting.Key == "Zombies") key = "Sandbox_ZombieCount";
        if (setting.Key == "Distribution") key = "Sandbox_ZombieDistribution";
        string description = Clean(setting.Description);
        // Some game/mod option names differ from their Lua keys. Resolve by their
        // localized tooltip before using the plain key as a fallback.
        string normalized = MatchText(description);
        foreach (var entry in tooltips)
        {
            if (normalized.StartsWith(entry.Value,StringComparison.OrdinalIgnoreCase))
            { key = entry.Key.Substring(0,entry.Key.Length-8); break; }
        }
        var originals = new Dictionary<string,string>(setting.Choices);
        foreach (string value in originals.Keys)
        {
            string translated;
            if (target.TryGetValue(key+"_option"+value,out translated)) setting.Choices[value] = translated;
            else
            {
                if (exact.TryGetValue(MatchText(originals[value]),out translated)) setting.Choices[value] = translated;
            }
        }
        // Defaults come from comments, not the current value: preserve that distinction.
        Match defaultValue = Regex.Match(description,@"(?:Varsayılan|Default)\s*=\s*(.+)$",RegexOptions.IgnoreCase);
        string suffix = "";
        if (defaultValue.Success)
        {
            string value = defaultValue.Groups[1].Value;
            var choice = originals.FirstOrDefault(p => p.Value == value);
            if (choice.Key != null) value = setting.Choices[choice.Key];
            suffix = (useEnglish ? "Default: " : "Varsayılan: ") + value;
            description = description.Substring(0,defaultValue.Index).Trim();
        }
        string help;
        if (target.TryGetValue(key+"_tooltip",out help)) description = help;
        else
        {
            if (exact.TryGetValue(MatchText(description),out help)) description = help;
        }
        setting.Description = (description + " " + suffix).Trim();
    }
}

sealed partial class Launcher
{
    int sandboxMetadataRequest;
    async void LocalizeSandboxSettings()
    {
        int request = ++sandboxMetadataRequest;
        var originalSettings = sandboxSettings;
        string source = sandboxSource, serverDirectory = ServerDir, profileName = Profile;
        bool english = UiLanguage.English;
        // Include locally installed mod catalogs. No downloads or changes to mod files.
        var roots = new List<string> { Path.Combine(data,"mods") };
        foreach (string id in WorkshopIds(workshop.Text))
            roots.Add(Path.Combine(serverDirectory,"steamapps","workshop","content","108600",id,"mods"));
        if (!IsHandleCreated) CreateControl();
        try
        {
            var translated = await Task.Run(() =>
            {
                var language = new SettingLanguage();
                language.Read(Path.Combine(serverDirectory,"media","lua","shared","Translate"));
                foreach (string root in roots.Where(Directory.Exists))
                {
                    try
                    {
                        foreach (string mod in Directory.EnumerateDirectories(root))
                        {
                            // Only known mod roots and build-version folders; never walk textures/maps.
                            var versions = new[]{mod}.Concat(Directory.EnumerateDirectories(mod).Where(p =>
                                Path.GetFileName(p) == "common" || Regex.IsMatch(Path.GetFileName(p),@"^\d+(?:\.\d+)*$")));
                            foreach (string version in versions)
                                language.Read(Path.Combine(version,"media","lua","shared","Translate"));
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                var result = SandboxDocument.Read(source);
                foreach (var setting in result) language.Apply(setting,english);
                return result;
            });
            if (IsDisposed || Disposing || request != sandboxMetadataRequest || sandboxFile == null ||
                Profile != profileName || ServerDir != serverDirectory || sandboxSettings != originalSettings) return;
            // Keep Setting object identities and edited literals: pending user edits remain intact.
            sandboxGrid.EndEdit();
            for (int i=0;i<originalSettings.Count;i++)
            {
                originalSettings[i].Description = translated[i].Description;
                originalSettings[i].Choices.Clear();
                foreach (var choice in translated[i].Choices) originalSettings[i].Choices[choice.Key] = choice.Value;
            }
            if (!sandboxRaw) RenderSandbox();
        }
        catch (Exception error)
        {
            if (!IsDisposed && !Disposing && request == sandboxMetadataRequest)
                Log("Setting descriptions: " + error.Message);
        }
    }
}
