using System;
using System.Collections.Generic;

partial class Launcher
{
    // Rebase only user-edited mod fields onto the latest server-written INI.
    static string MergeModEdits(string baseline,string disk,IDictionary<string,string> edited)
    {
        var original = Parse(baseline);
        var current = Parse(disk);
        var changes = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in new[]{"WorkshopItems","Mods","Map"})
        {
            string desired = edited[key];
            string before = JoinItems(Value(original,key),false);
            string latest = JoinItems(Value(current,key),false);
            if (desired == before || desired == latest) continue;
            if (latest != before)
                throw new InvalidOperationException(UiLanguage.Text("Aynı mod alanı hem diskte hem burada değişti. Değişikliklerin korunuyor; çakışan alan: ") + key);
            changes[key] = desired;
        }
        string result = Merge(disk,changes);
        if (Value(Parse(result),"Map").Length == 0)
            throw new InvalidOperationException(UiLanguage.Text("En az bir harita adı gir."));
        return result;
    }

    static void TestModMerge()
    {
        const string baseline = "# original\r\nWorkshopItems=123\r\nMods=Base\r\nMap=Muldraugh, KY\r\nPVP=true\r\n";
        string disk = baseline.Replace("# original","# rewritten by server").Replace("PVP=true","PVP=false") + "ResetID=456\r\n";
        var edits = new Dictionary<string,string>{{"WorkshopItems","123;456"},{"Mods","Base;Extra"},{"Map","Muldraugh, KY"}};
        string saved = MergeModEdits(baseline,disk,edits);
        if (saved != disk.Replace("WorkshopItems=123","WorkshopItems=123;456").Replace("Mods=Base","Mods=Base;Extra"))
            throw new Exception("Mod save lost external settings or local mod edits");
        if (MergeModEdits(baseline,saved,edits) != saved)
            throw new Exception("Identical mod edits should not conflict");
        edits["Mods"] = "Base";
        if (Value(Parse(MergeModEdits(baseline,saved,edits)),"Mods") != "Base;Extra")
            throw new Exception("Unedited mod field overwrote disk change");
        foreach (string key in new[]{"WorkshopItems","Mods","Map"})
        {
            var conflict = new Dictionary<string,string>{{"WorkshopItems","123"},{"Mods","Base"},{"Map","Muldraugh, KY"}};
            conflict[key] += ";Local";
            bool rejected = false;
            try { MergeModEdits(baseline,Merge(baseline,new Dictionary<string,string>{{key,"External"}}),conflict); }
            catch (InvalidOperationException) { rejected = true; }
            if (!rejected) throw new Exception("Conflicting mod edits were silently overwritten: " + key);
        }
    }
}
