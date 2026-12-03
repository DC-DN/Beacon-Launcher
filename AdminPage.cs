using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher
{
    Button playerPicker, grantAdmin, revokeAdmin, kickPlayer, banPlayer;
    readonly Label adminStatus = new Label();
    string[] knownPlayers = new string[0];
    string selectedPlayer;
    bool grantingAdmin, loadingPlayers;
    int playerLoadVersion;
    readonly ListBox bannedPlayers = new ListBox();
    readonly Label banStatus = new Label();
    Button unbanPlayer;
    bool loadingBans, unbanning;
    int banLoadVersion;
    sealed class BanEntry
    {
        public string Name, SteamId;
        public override string ToString() { return string.IsNullOrEmpty(Name) ? "Steam ID: " + SteamId : Name + (string.IsNullOrEmpty(SteamId) ? "" : "  •  " + SteamId); }
    }

    void BuildAdminPage()
    {
        var layout = LayoutFor(adminPage);
        Section(layout,UiLanguage.Text("Oyuncu yetkileri"));
        Note(layout,UiLanguage.Text("Seçili sunucu profiline daha önce bağlanan oyuncuların oyun kullanıcı adları."));
        playerPicker = ButtonFor(UiLanguage.Text("Oyuncu seç  ⌄"),() => ShowDarkChoices(playerPicker,new Point(0,playerPicker.Height),knownPlayers,index => {
            selectedPlayer = knownPlayers[index];
            playerPicker.Text = selectedPlayer + "  ⌄";
            RefreshAdminButtons();
        }));
        grantAdmin = ButtonFor(UiLanguage.Text("Admin yap"),() => ChangeAdmin(true));
        revokeAdmin = ButtonFor(UiLanguage.Text("Adminliği kaldır"),() => ChangeAdmin(false));
        Row(layout,playerPicker,grantAdmin,revokeAdmin,ButtonFor(UiLanguage.Text("Oyuncuları yenile"),LoadPlayers));
        kickPlayer = ButtonFor(UiLanguage.Text("Sunucudan at"),() => ModeratePlayer(false));
        banPlayer = ButtonFor(UiLanguage.Text("Oyuncuyu banla"),() => ModeratePlayer(true));
        Row(layout,kickPlayer,banPlayer);
        Note(layout,UiLanguage.Text("Yukarıdaki listeden oyuncu seç. Atılan oyuncu tekrar bağlanabilir; banlanan hesap bağlanamaz. İşlemler için sunucu açık olmalı."));
        adminStatus.MaximumSize = new Size(670,0);
        adminStatus.AutoSize = true;
        adminStatus.ForeColor = Muted;
        adminStatus.Margin = new Padding(4,8,4,5);
        AddRow(layout,adminStatus);
        Section(layout,UiLanguage.Text("Banlanan oyuncular"));
        bannedPlayers.Height = 180;
        bannedPlayers.Dock = DockStyle.Top;
        bannedPlayers.BackColor = Surface;
        bannedPlayers.ForeColor = Ink;
        bannedPlayers.SelectedIndexChanged += delegate { RefreshAdminButtons(); };
        AddRow(layout,bannedPlayers);
        unbanPlayer = ButtonFor(UiLanguage.Text("Banı kaldır"),UnbanPlayer);
        Row(layout,unbanPlayer,ButtonFor(UiLanguage.Text("Ban listesini yenile"),LoadBans));
        banStatus.AutoSize = true;
        banStatus.MaximumSize = new Size(670,0);
        banStatus.ForeColor = Muted;
        AddRow(layout,banStatus);
        RefreshAdminButtons();
    }

    void RefreshAdminButtons()
    {
        if (grantAdmin == null) return;
        playerPicker.Enabled = !loadingPlayers && !grantingAdmin && knownPlayers.Length > 0;
        grantAdmin.Enabled = playerPicker.Enabled && selectedPlayer != null && Running && serverReady && !stopping && !busy;
        revokeAdmin.Enabled = kickPlayer.Enabled = banPlayer.Enabled = grantAdmin.Enabled;
        if (unbanPlayer != null) unbanPlayer.Enabled = !loadingBans && !unbanning && bannedPlayers.SelectedItem != null && Running && serverReady && !stopping && !busy;
    }

    static BanEntry[] ReadBans(string path)
    {
        if (!File.Exists(path)) return new BanEntry[0];
        var entries = new List<BanEntry>();
        var columns = new HashSet<string>(LocalSqlite.Read(path,"PRAGMA table_info(whitelist)",1).Select(x=>x[0]),StringComparer.OrdinalIgnoreCase);
        if (columns.Contains("username") && columns.Contains("banned"))
            entries.AddRange(LocalSqlite.Read(path,"SELECT username FROM whitelist WHERE banned=1 OR lower(banned)='true'",0)
                .Select(x=>new BanEntry { Name=x[0] }));
        if (LocalSqlite.Read(path,"PRAGMA table_info(bannedip)",1).Any(x=>x[0]=="username"))
            entries.AddRange(LocalSqlite.Read(path,"SELECT username FROM bannedip WHERE username IS NOT NULL AND username<>''",0)
                .Select(x=>new BanEntry { Name=x[0] }));
        if (LocalSqlite.Read(path,"PRAGMA table_info(bannedid)",1).Any(x=>x[0]=="steamid"))
        {
            var accounts = columns.Contains("steamid") && columns.Contains("username") ?
                LocalSqlite.Read(path,"SELECT username,steamid FROM whitelist",0,1) : new List<string[]>();
            foreach (var row in LocalSqlite.Read(path,"SELECT steamid FROM bannedid",0))
            {
                var account = accounts.FirstOrDefault(x=>x[1]==row[0]);
                entries.Add(new BanEntry { Name=account == null ? null : account[0], SteamId=row[0] });
            }
        }
        return entries.Where(x=>!string.IsNullOrWhiteSpace(x.Name) || !string.IsNullOrWhiteSpace(x.SteamId))
            .GroupBy(x=>string.IsNullOrEmpty(x.Name) ? "id:"+x.SteamId : "name:"+x.Name)
            .Select(g=>g.OrderByDescending(x=>!string.IsNullOrEmpty(x.SteamId)).First())
            .OrderBy(x=>x.ToString(),StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    async void LoadBans()
    {
        int version = ++banLoadVersion;
        loadingBans = true;
        bannedPlayers.Items.Clear();
        RefreshAdminButtons();
        try
        {
            string profileName = Profile;
            string path = Path.Combine(data,"db",profileName+".db");
            var entries = await Task.Run(()=>ReadBans(path));
            if (IsDisposed || version != banLoadVersion || Profile != profileName) return;
            bannedPlayers.Items.AddRange(entries);
            banStatus.Text = entries.Length == 0 ? UiLanguage.Text("Banlanan oyuncu yok.") : entries.Length + UiLanguage.Text(" banlı oyuncu");
        }
        catch (Exception error) { if (!IsDisposed && version == banLoadVersion) banStatus.Text = error.Message; }
        finally { if (!IsDisposed && version == banLoadVersion) { loadingBans=false; RefreshAdminButtons(); } }
    }

    async void UnbanPlayer()
    {
        if (!unbanPlayer.Enabled) return;
        var entry = (BanEntry)bannedPlayers.SelectedItem;
        string profileName = Profile;
        string path = Path.Combine(data,"db",profileName+".db");
        var process = server;
        unbanning = true;
        RefreshAdminButtons();
        try
        {
            var commands = new List<string>();
            if (!string.IsNullOrEmpty(entry.Name)) commands.Add("unbanuser " + PlayerCommandArgument(entry.Name));
            if (!string.IsNullOrEmpty(entry.SteamId))
            {
                ulong steamId;
                if (!ulong.TryParse(entry.SteamId,out steamId)) throw new InvalidOperationException("Invalid Steam ID");
                commands.Add("unbanid " + steamId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            foreach (var command in commands) process.StandardInput.WriteLine(command);
            process.StandardInput.Flush();
            bool confirmed = false;
            for (int i=0;i<8 && Running && server==process;i++)
            {
                await Task.Delay(600);
                if (IsDisposed || Profile != profileName) return;
                var remaining = await Task.Run(()=>ReadBans(path));
                if (IsDisposed || Profile != profileName) return;
                if (!remaining.Any(x=>(!string.IsNullOrEmpty(entry.Name) && x.Name==entry.Name) ||
                    (!string.IsNullOrEmpty(entry.SteamId) && x.SteamId==entry.SteamId))) { confirmed=true; break; }
            }
            LoadBans();
            adminStatus.Text = UiLanguage.Text(confirmed ? "Oyuncunun banı kaldırıldı." : "Ban kaldırma doğrulanamadı. Konsol çıktısını kontrol et.");
        }
        catch (Exception error) { if (!IsDisposed) banStatus.Text = error.Message; }
        finally { if (!IsDisposed) { unbanning=false; RefreshAdminButtons(); } }
    }

    static string[] ReadKnownPlayers(string dataDir,string profileName)
    {
        string accountDb = Path.Combine(dataDir,"db",profileName+".db");
        string playersDb = Path.Combine(dataDir,"Saves","Multiplayer",profileName,"players.db");
        var names = new List<string>();
        if (File.Exists(playersDb))
        {
            var fields = LocalSqlite.Read(playersDb,"PRAGMA table_info(networkPlayers)",1);
            if (fields.Any(row => row[0].Equals("username",StringComparison.OrdinalIgnoreCase)))
                names.AddRange(LocalSqlite.Read(playersDb,"SELECT DISTINCT username FROM networkPlayers WHERE username IS NOT NULL",0).Select(row=>row[0]));
        }
        if (File.Exists(accountDb))
        {
            var fields = LocalSqlite.Read(accountDb,"PRAGMA table_info(whitelist)",1);
            var columns = new HashSet<string>(fields.Select(row=>row[0]),StringComparer.OrdinalIgnoreCase);
            if (columns.Contains("username") && columns.Contains("lastConnection"))
                names.AddRange(LocalSqlite.Read(accountDb,"SELECT DISTINCT username FROM whitelist WHERE lastConnection IS NOT NULL AND trim(lastConnection) NOT IN ('','0')",0).Select(row=>row[0]));
        }
        return names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal)
            .OrderBy(name => name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    async void LoadPlayers()
    {
        LoadBans();
        int version = ++playerLoadVersion;
        loadingPlayers = true;
        RefreshAdminButtons();
        adminStatus.Text = UiLanguage.Text("Oyuncu geçmişi okunuyor…");
        try
        {
            string name = Profile;
            var players = await Task.Run(() => ReadKnownPlayers(data,name));
            if (version != playerLoadVersion || IsDisposed) return;
            knownPlayers = players;
            if (!knownPlayers.Contains(selectedPlayer))
            {
                selectedPlayer = null;
                playerPicker.Text = UiLanguage.Text("Oyuncu seç  ⌄");
            }
            adminStatus.Text = players.Length == 0 ? UiLanguage.Text("Bu profilde bağlantı geçmişi olan oyuncu bulunamadı.") :
                players.Length + UiLanguage.Text(" oyuncu • Yönetim işlemleri için sunucu açık olmalı.");
        }
        catch (Exception e) { if (version == playerLoadVersion && !IsDisposed) adminStatus.Text = UiLanguage.Text("Oyuncu geçmişi okunamadı: ") + e.Message; }
        finally { if (version == playerLoadVersion && !IsDisposed) { loadingPlayers = false; RefreshAdminButtons(); } }
    }

    static string AdminCommand(string name)
    {
        return "setaccesslevel " + PlayerCommandArgument(name) + " admin";
    }

    static string RevokeAdminCommand(string name,bool modernRoles)
    {
        return "setaccesslevel " + PlayerCommandArgument(name) + (modernRoles ? " user" : " none");
    }

    static string PlayerCommandArgument(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[]{'"','\\'}) >= 0 || name.Any(char.IsControl))
            throw new InvalidOperationException(UiLanguage.Text("Bu oyuncu adı konsol komutuyla güvenli biçimde gönderilemiyor."));
        return "\"" + name + "\"";
    }

    static string ModerationCommand(string name,bool ban)
    {
        return (ban ? "banuser " : "kickuser ") + PlayerCommandArgument(name);
    }

    async void ModeratePlayer(bool ban)
    {
        if (!(ban ? banPlayer : kickPlayer).Enabled) return;
        string player = selectedPlayer;
        try
        {
            string command = ModerationCommand(player,ban);
            if (ban && MessageBox.Show(this,player + "\n\n" + UiLanguage.Text("Bu oyuncunun sunucuya girişini banlamak istiyor musun?"),
                UiLanguage.Text("Oyuncuyu banla"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!Running || !serverReady || stopping || busy) return;
            server.StandardInput.WriteLine(command);
            server.StandardInput.Flush();
            adminStatus.Text = player + " • " + UiLanguage.Text(ban ?
                "Ban komutu gönderildi. Sonucu Konsol’dan kontrol et." :
                "Sunucudan atma komutu gönderildi. Sonucu Konsol’dan kontrol et.");
            if (ban) { await Task.Delay(1000); if (!IsDisposed) LoadBans(); }
        }
        catch (Exception error) { adminStatus.Text = error.Message; }
    }

    static string ReadPlayerRole(string accountDb,string player)
    {
        if (!File.Exists(accountDb)) return null;
        var columns = new HashSet<string>(LocalSqlite.Read(accountDb,"PRAGMA table_info(whitelist)",1).Select(row=>row[0]),StringComparer.OrdinalIgnoreCase);
        if (!columns.Contains("username")) return null;
        string role = columns.Contains("role") ? "role" : columns.Contains("accesslevel") ? "accesslevel" : null;
        if (role == null) return null;
        var account = LocalSqlite.Read(accountDb,"SELECT username,"+role+" FROM whitelist",0,1).FirstOrDefault(row => row[0] == player);
        return account == null ? null : account[1];
    }

    async void ChangeAdmin(bool grant)
    {
        if (!(grant ? grantAdmin : revokeAdmin).Enabled) return;
        string player = selectedPlayer;
        string profileName = Profile;
        string path = Path.Combine(data,"db",profileName+".db");
        var process = server;
        grantingAdmin = true;
        RefreshAdminButtons();
        try
        {
            var columns = LocalSqlite.Read(path,"PRAGMA table_info(whitelist)",1).Select(row=>row[0]).ToArray();
            bool modernRoles = columns.Contains("role",StringComparer.OrdinalIgnoreCase);
            if (!modernRoles && !columns.Contains("accesslevel",StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException(UiLanguage.Text("Oyuncu yetki bilgisi okunamadı."));
            process.StandardInput.WriteLine(grant ? AdminCommand(player) : RevokeAdminCommand(player,modernRoles));
            process.StandardInput.Flush();
            adminStatus.Text = player + UiLanguage.Text(grant ? " için admin komutu gönderildi. Sunucu kaydı doğrulanıyor…" : " için adminliği kaldırma komutu gönderildi. Sunucu kaydı doğrulanıyor…");
            bool confirmed = false;
            for (int attempt = 0; attempt < 8 && server == process && Running && !confirmed; attempt++)
            {
                await Task.Delay(600);
                if (IsDisposed || Profile != profileName) return;
                string role = await Task.Run(() => ReadPlayerRole(path,player));
                confirmed = role != null && (grant ? role.Equals("admin",StringComparison.OrdinalIgnoreCase) :
                    modernRoles ? role.Equals("user",StringComparison.OrdinalIgnoreCase) : role.Length == 0 || role.Equals("none",StringComparison.OrdinalIgnoreCase));
            }
            if (!IsDisposed && Profile == profileName) adminStatus.Text = confirmed ? player + UiLanguage.Text(grant ? " artık admin." : " artık normal oyuncu; admin yetkisi kaldırıldı.") :
                UiLanguage.Text("Komut gönderildi. Yetki veritabanından doğrulanamadı. Konsol çıktısını kontrol et.");
        }
        catch (Exception e) { if (!IsDisposed) adminStatus.Text = e.Message; }
        finally { if (!IsDisposed) { grantingAdmin = false; RefreshAdminButtons(); } }
    }

    static class LocalSqlite
    {
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int bytes,out IntPtr stmt,IntPtr tail);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt,int column);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt,int column);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int milliseconds);

        internal static List<string[]> Read(string path,string query,params int[] columns)
        {
            IntPtr db = IntPtr.Zero, stmt = IntPtr.Zero;
            var result = new List<string[]>();
            try
            {
                if (sqlite3_open_v2(Utf8.GetBytes(path+"\0"),out db,1,IntPtr.Zero) != 0)
                    throw new IOException(UiLanguage.Text("SQLite dosyası salt okunur açılamadı."));
                sqlite3_busy_timeout(db,900);
                if (sqlite3_prepare_v2(db,Utf8.GetBytes(query+"\0"),-1,out stmt,IntPtr.Zero) != 0)
                    throw new IOException(UiLanguage.Text("Oyuncu tablosu okunamadı."));
                int status;
                while ((status = sqlite3_step(stmt)) == 100)
                {
                    var row = new string[columns.Length];
                    for (int i = 0; i < row.Length; i++)
                    {
                        IntPtr pointer = sqlite3_column_text(stmt,columns[i]);
                        var bytes = new byte[sqlite3_column_bytes(stmt,columns[i])];
                        if (pointer != IntPtr.Zero && bytes.Length > 0) Marshal.Copy(pointer,bytes,0,bytes.Length);
                        row[i] = Utf8.GetString(bytes);
                    }
                    result.Add(row);
                }
                if (status != 101) throw new IOException(UiLanguage.Text("Oyuncu veritabanı okunamadı (SQLite ") + status + ").");
                return result;
            }
            finally
            {
                if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
                if (db != IntPtr.Zero) sqlite3_close(db);
            }
        }
    }
}

