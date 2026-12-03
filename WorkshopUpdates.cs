using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

sealed partial class Launcher
{
    WorkshopItem[] workshopUpdateTargets;
    string WorkshopDirectory { get { return Path.Combine(ServerDir,"steamapps","workshop"); } }

    static Dictionary<string,long> InstalledWorkshopVersions(string manifest)
    {
        var installed = new Dictionary<string,long>(StringComparer.Ordinal);
        Match section = Regex.Match(manifest,"(?s)\"WorkshopItemsInstalled\"\\s*\\{(?<items>(?:\\s*\"[0-9]+\"\\s*\\{[^{}]*\\})*)\\s*\\}");
        if (!section.Success) return installed;
        foreach (Match item in Regex.Matches(section.Groups["items"].Value,"\"([0-9]+)\"\\s*\\{([^{}]*)\\}"))
        {
            Match time = Regex.Match(item.Groups[2].Value,"\"timeupdated\"\\s*\"([0-9]+)\"",RegexOptions.IgnoreCase);
            long version;
            if (long.TryParse(time.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out version))
                installed[item.Groups[1].Value] = version;
        }
        return installed;
    }

    static bool WorkshopIsCurrent(WorkshopItem item,IDictionary<string,long> installed,bool contentExists)
    {
        long version;
        return contentExists && item.Updated > 0 && installed.TryGetValue(item.Id,out version) && version >= item.Updated;
    }

    WorkshopItem[] PendingWorkshopUpdates(IEnumerable<WorkshopItem> items)
    {
        string directory = WorkshopDirectory;
        string manifest = Path.Combine(directory,"appworkshop_108600.acf");
        var installed = InstalledWorkshopVersions(File.Exists(manifest) ? File.ReadAllText(manifest) : "");
        return items.Where(item => !WorkshopIsCurrent(item,installed,
            Directory.Exists(Path.Combine(directory,"content","108600",item.Id)))).ToArray();
    }

    async Task CheckAndUpdateWorkshop()
    {
        string ini = ReadIni();
        string[] ids = WorkshopIds(Value(Parse(ini),"WorkshopItems"));
        if (loaded && !WorkshopIds(workshop.Text).SequenceEqual(ids))
            throw new InvalidOperationException(UiLanguage.Text("Önce değişen Workshop listesini Modları kaydet ile profile uygula."));
        if (ids.Length == 0) throw new InvalidOperationException(UiLanguage.Text("Kayıtlı profilde Workshop öğesi yok."));
        workshopStatus.Text = UiLanguage.Text("Steam Workshop sürümleri kontrol ediliyor…");
        try
        {
            var found = await LookupWorkshop(ids);
            if (ReadIni() != ini) throw new InvalidOperationException(UiLanguage.Text("Kontrol sırasında profil değişti. Tekrar dene."));
            foreach (var item in found) workshopCache[item.Id] = item;
            RenderWorkshopList();
            var known = found.Where(item => item.Updated > 0).ToArray();
            var unknown = ids.Except(known.Select(item => item.Id)).ToArray();
            foreach (string id in unknown) Log(UiLanguage.Text("Workshop sürümü doğrulanamadı: ") + id);
            var pending = PendingWorkshopUpdates(known);
            string unknownStatus = unknown.Length == 0 ? "" : " • " + unknown.Length + UiLanguage.Text(" öğe doğrulanamadı");
            if (pending.Length == 0)
            {
                workshopStatus.Text = known.Length + " / " + ids.Length + UiLanguage.Text(" Workshop öğesi güncel") + unknownStatus + ".";
                return;
            }
            workshopStatus.Text = pending.Length + UiLanguage.Text(" Workshop öğesi güncelleniyor") + unknownStatus + ".";
            Log(workshopStatus.Text);
            foreach (var item in pending) Log(UiLanguage.Text("Bekleyen Workshop öğesi: ") + item.ToString());
            workshopUpdateTargets = pending;
            await StartServer();
        }
        catch
        {
            workshopUpdateTargets = null;
            workshopStatus.Text = UiLanguage.Text("Workshop kontrolü veya güncellemesi tamamlanamadı.");
            throw;
        }
    }

    void FinishWorkshopUpdate()
    {
        var targets = workshopUpdateTargets;
        workshopUpdateTargets = null;
        if (targets == null) return;
        try
        {
            var pending = PendingWorkshopUpdates(targets);
            workshopStatus.Text = (targets.Length-pending.Length) + " / " + targets.Length + UiLanguage.Text(" Workshop güncellemesi doğrulandı.");
            foreach (var item in pending) Log(UiLanguage.Text("Güncelleme doğrulanamadı: ") + item.ToString());
        }
        catch (IOException)
        {
            workshopStatus.Text = UiLanguage.Text("Workshop güncellemesi tamamlandı mı kontrol edilemedi. Steam kayıt dosyası okunamadı.");
        }
        Log(workshopStatus.Text);
    }
}

