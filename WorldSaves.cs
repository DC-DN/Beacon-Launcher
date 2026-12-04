using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher
{
    readonly Label worldStatus = new Label();
    Button worldSelect, worldDelete;
    string softResetBackup;
    volatile bool softResetComplete;
    bool softResetFailed;
    string WorldPath { get { return Path.Combine(data,"Saves","Multiplayer",Profile); } }
    string PendingWorlds { get { return Path.Combine(root,"Profiles"); } }
    string WorldArchives { get { return Path.Combine(data,"KnoxKayıtYedekleri"); } }

    static bool IsArchivedWorld(string name,string saveDirectory,string archiveDirectory,string pendingMarker)
    {
        if (Directory.Exists(Path.Combine(saveDirectory,name)) || !Directory.Exists(archiveDirectory)) return false;
        var pending = File.Exists(pendingMarker) ? File.GetLastWriteTimeUtc(pendingMarker) : DateTime.MinValue;
        string pattern = @"\A" + Regex.Escape(name) + @"_\d{8}_\d{6}_silinen_[0-9a-f]{6}\z";
        return Directory.EnumerateDirectories(archiveDirectory,name+"_*_silinen_*").Any(path =>
            Regex.IsMatch(Path.GetFileName(path),pattern,RegexOptions.IgnoreCase) &&
            Directory.Exists(Path.Combine(path,name)) && Directory.GetLastWriteTimeUtc(path) >= pending);
    }

    bool IsArchivedWorld(string name)
    {
        return IsArchivedWorld(name,Path.Combine(data,"Saves","Multiplayer"),WorldArchives,Path.Combine(PendingWorlds,name+".profile"));
    }

    TableLayoutPanel BuildWorldControls(TableLayoutPanel homeLayout)
    {
        var card = AddCard(homeLayout,UiLanguage.Text("Sunucu kayıtları"),164);
        worldSelect = ButtonFor(UiLanguage.Text("Kayıt seç"),ChooseWorld,true);
        worldDelete = ButtonFor(UiLanguage.Text("Kaydı sil"),DeleteWorld,true);
        Row(card,worldSelect,ButtonFor(UiLanguage.Text("Yeni kayıt"),NewWorld,true),worldDelete);
        worldStatus.AutoSize = true;
        worldStatus.Margin = new Padding(4,8,4,4);
        worldStatus.ForeColor = Muted;
        AddRow(card,worldStatus);
        ((SurfaceCard)card).Hero = true;
        return card;
    }

    void RefreshWorldControls()
    {
        if (worldSelect == null) return;
        string name = profile.Text.Trim();
        bool selected = ValidProfileName(name);
        bool exists = selected && Directory.Exists(WorldPath);
        bool idle = !busy && !Running;
        worldSelect.Text = selected ? UiLanguage.Text("Kayıt: ") + name + "  ⌄" : UiLanguage.Text("Kayıt seç  ⌄");
        worldDelete.Enabled = idle && exists;
        worldStatus.Text = !selected ? UiLanguage.Text("Bir kayıt seç veya yeni kayıt ekle.") : exists ? UiLanguage.Text("Dünya kaydı mevcut.") :
            UiLanguage.Text("Yeni dünya ilk başlatmada oluşturulur.");
    }

    IEnumerable<string> WorldNames()
    {
        string profiles = Path.Combine(data,"Server");
        var names = new List<string>();
        if (Directory.Exists(profiles)) names.AddRange(Directory.EnumerateFiles(profiles,"*.ini").Select(Path.GetFileNameWithoutExtension));
        if (Directory.Exists(PendingWorlds)) names.AddRange(Directory.EnumerateFiles(PendingWorlds,"*.profile").Select(Path.GetFileNameWithoutExtension));
        if (ValidProfileName(profile.Text.Trim())) names.Add(profile.Text.Trim());
        return names.Where(ValidProfileName).Distinct(StringComparer.OrdinalIgnoreCase).Where(name => !IsArchivedWorld(name))
            .OrderBy(x => x,StringComparer.CurrentCultureIgnoreCase);
    }
    void ChooseWorld()
    {
        var worlds = WorldNames().ToArray();
        if (worlds.Length == 0) return;
        ShowDarkChoices(worldSelect,new Point(0,worldSelect.Height),worlds,index => Guard(() => SwitchWorld(worlds[index])));
    }

    void SwitchWorld(string name)
    {
        string previous = profile.Text;
        profile.Text = name;
        try { SavePreferences(); }
        catch { profile.Text = previous; throw; }
        RefreshWorldControls();
    }

    void NewWorld()
    {
        using (var dialog = new Form { Text = UiLanguage.Text("Yeni sunucu kaydı"), Size = new Size(440,175), MinimizeBox = false, MaximizeBox = false,
            StartPosition = FormStartPosition.CenterParent, BackColor = Background, ForeColor = Ink, Font = Font, ShowInTaskbar = false })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12) };
            dialog.Controls.Add(layout);
            var nameBox = new TextBox();
            Field(layout,UiLanguage.Text("Kayıt adı • harf, rakam, _ ve -"),nameBox,"");
            var add = new SoftButton { Text = UiLanguage.Text("Kaydı ekle"), AutoSize = true, Height = 34, BackColor = Surface, ForeColor = Ink };
            add.FlatAppearance.MouseOverBackColor = Hover;
            add.Click += delegate {
                try
                {
                    string name = nameBox.Text.Trim();
                    if (!ValidProfileName(name)) throw new InvalidOperationException(UiLanguage.Text("Geçerli bir sunucu profil adı gir."));
                    if (WorldNames().Contains(name,StringComparer.OrdinalIgnoreCase) ||
                        Directory.Exists(Path.Combine(data,"Saves","Multiplayer",name)))
                        throw new InvalidOperationException(UiLanguage.Text("Bu adla zaten bir kayıt var."));
                    Directory.CreateDirectory(PendingWorlds);
                    string marker = Path.Combine(PendingWorlds,name+".profile");
                    using (File.Create(marker)) {}
                    try { SwitchWorld(name); }
                    catch { File.Delete(marker); throw; }
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception e) { MessageBox.Show(dialog,e.Message,dialog.Text); }
            };
            Row(layout,add);
            dialog.AcceptButton = add;
            dialog.ShowDialog(this);
        }
    }

    string WorldArchive(string operation)
    {
        return Path.Combine(WorldArchives,Profile+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+operation+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
    }
    IEnumerable<string> WorldFiles()
    {
        yield return WorldPath;
        yield return WorldPath+"_player";
        string database = Path.Combine(data,"db",Profile+".db");
        foreach (string suffix in new[]{"","-wal","-shm","-journal"}) yield return database+suffix;
    }

    void DeleteWorld()
    {
        if (!Directory.Exists(WorldPath)) return;
        if (MessageBox.Show(this,Profile+UiLanguage.Text(" dünyası, karakter kayıtları ve sunucu veritabanı aktif konumdan kaldırılacak. Dosyalar yedek klasörüne taşınacak. Profil ayarları kalır. Devam edilsin mi?"),
            UiLanguage.Text("Sunucu kaydını sil"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        string archive = WorldArchive("silinen");
        ArchiveWorldEntries(WorldFiles(),archive);
        profile.Text = WorldNames().FirstOrDefault() ?? "";
        SavePreferences();
        RefreshWorldControls();
        worldStatus.Text = UiLanguage.Text("Dünya kaldırıldı. Yedek: ") + archive;
        Log(worldStatus.Text);
    }

    static void ArchiveWorldEntries(IEnumerable<string> paths,string archive)
    {
        Directory.CreateDirectory(archive);
        var moved = new List<Tuple<string,string,bool>>();
        try
        {
            foreach(string source in paths)
            {
                bool directory = Directory.Exists(source);
                if (!directory && !File.Exists(source)) continue;
                RejectLink(source);
                string target = Path.Combine(archive,Path.GetFileName(source));
                if (directory) Directory.Move(source,target); else File.Move(source,target);
                moved.Add(Tuple.Create(source,target,directory));
            }
        }
        catch
        {
            foreach (var entry in moved.AsEnumerable().Reverse())
                if (entry.Item3) Directory.Move(entry.Item2,entry.Item1); else File.Move(entry.Item2,entry.Item1);
            throw;
        }
    }
    static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException(UiLanguage.Text("Bağlantı niteliğindeki dosya veya klasör işlenemedi: ") + path);
    }
    static void CopyWorldEntry(string source,string target)
    {
        if (Directory.Exists(source))
        {
            RejectLink(source);
            Directory.CreateDirectory(target);
            foreach (string entry in Directory.EnumerateFileSystemEntries(source))
                CopyWorldEntry(entry,Path.Combine(target,Path.GetFileName(entry)));
        }
        else if (File.Exists(source))
        {
            RejectLink(source);
            File.Copy(source,target,false);
        }
    }

    async Task SoftResetWorld()
    {
        if (!Directory.Exists(WorldPath)) throw new InvalidOperationException(UiLanguage.Text("Soft Reset için mevcut bir dünya kaydı gerekli."));
        if (!File.Exists(Path.Combine(ServerDir,"StartServer64.bat"))) throw new InvalidOperationException(UiLanguage.Text("Önce sunucuyu kur."));
        if (MessageBox.Show(this,Profile+UiLanguage.Text(" dünyasında oyunun yerleşik Soft Reset işlemi çalıştırılacak. Yapılar korunur, yerdeki ve kaplardaki eşyalar, cesetler ve zombiler temizlenebilir. Oyun saati ve bazı dünya verileri sıfırlanır. Önce yedek alınacak."),
            "Soft Reset",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        string archive = WorldArchive("soft-reset");
        string ini = IniPath;
        string[] files = WorldFiles().Concat(new[]{ini,Path.Combine(data,"Server",Profile+"_SandboxVars.lua"),
            Path.Combine(data,"Server",Profile+"_spawnregions.lua"),Path.Combine(data,"Server",Profile+"_spawnpoints.lua")}).ToArray();
        Log(UiLanguage.Text("Soft Reset öncesi yedek alınıyor: ") + archive);
        ShowPage(console);
        await Task.Run(() => {
            Directory.CreateDirectory(archive);
            foreach (string source in files) CopyWorldEntry(source,Path.Combine(archive,Path.GetFileName(source)));
        });
        softResetBackup = archive;
        softResetComplete = false;
        try { await StartServerWithNetwork(false,null,true); }
        catch { softResetBackup = null; throw; }
    }

    static string AddSoftResetArgument(string line)
    {
        return Regex.Replace(line,@"(?i)(java(?:\.exe)?""?)([ \t]+)", "$1$2-Dsoftreset ",RegexOptions.None);
    }

    static bool IsSoftResetAbort(string line)
    {
        return line.TrimEnd().EndsWith("> Server Terminated.",StringComparison.OrdinalIgnoreCase);
    }

    async void HandleSoftResetAbort(Process process)
    {
        if (softResetFailed) return;
        softResetFailed = true;
        RefreshState();
        Log(UiLanguage.Text("Soft Reset hata verdi. Oyun işleminin kapanması bekleniyor."));
        await Task.Delay(TimeSpan.FromSeconds(10));
        if (IsDisposed || server != process || !Running) return;
        try
        {
            using (var cleanup = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),
                "/PID " + process.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true }))
            {
                await Task.Run(() => cleanup.WaitForExit());
                if (!IsDisposed && cleanup.ExitCode != 0 && server == process && Running)
                    Log(UiLanguage.Text("Takılı Soft Reset işlemi kapatılamadı. Görev Yöneticisini kontrol et."));
            }
        }
        catch (Exception e) { if (!IsDisposed) Log(e.Message); }
    }

    void FinishSoftReset()
    {
        if (softResetBackup == null) return;
        softResetFailed = !softResetComplete;
        Log(softResetComplete ? UiLanguage.Text("Oyun Soft Reset işleminin tamamlandığını bildirdi.") :
            UiLanguage.Text("Soft Reset tamamlandığı doğrulanamadı. Konsol günlüğünü kontrol et."));
        Log(UiLanguage.Text("Soft Reset öncesi yedek: ") + softResetBackup);
        softResetBackup = null;
    }
}




