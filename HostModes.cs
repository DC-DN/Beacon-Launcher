using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher
{
    readonly TextBox tunnelAddress = new TextBox();
    readonly Label tunnelStatus = new Label();
    Process playit;
    int[] sessionPorts;
    string TunnelPreference { get { return Path.Combine(root,"Playit",Profile+".address"); } }
    const string PlayitHash = "b56ab11d8e6d4cd866acf2eb79ba9aeb70d1a2a97db2cc23bd297066306ba86e";
    const string PlayitDownload = "https://github.com/playit-cloud/playit-agent/releases/download/v2.0.2/playit-windows-x86_64-signed.exe";

    Panel[] BuildHostTabs(Panel page)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(24,13,24,0) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        page.Controls.Add(layout);
        var area = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var direct = new Panel { Dock = DockStyle.Fill };
        var tunnel = new Panel { Dock = DockStyle.Fill };
        var directTab = ButtonFor(UiLanguage.Text("Statik IP"),() => {});
        var tunnelTab = ButtonFor(UiLanguage.Text("Statik IP olmadan · Tünel"),() => {});
        Action<bool> select = useTunnel => {
            bool changed = useTunnel ? !tunnel.Visible : !direct.Visible;
            FinishPageMotion();
            direct.Visible = !useTunnel;
            tunnel.Visible = useTunnel;
            SelectPill(directTab,!useTunnel);
            SelectPill(tunnelTab,useTunnel);
            if (changed && page.Visible) AnimatePage(useTunnel ? tunnel : direct);
        };
        directTab.Click += delegate { select(false); };
        tunnelTab.Click += delegate { select(true); };
        Row(layout,directTab,tunnelTab);
        layout.Controls.Add(area,0,layout.RowCount++);
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        area.Controls.Add(direct);
        area.Controls.Add(tunnel);
        select(false);
        var body = LayoutFor(tunnel,true);
        Section(body,UiLanguage.Text("Playit tüneli"));
        Note(body,UiLanguage.Text("1. Playit’i aç ve hesabına bağla. Panelde Project Zomboid tüneli oluşturup yerel portu atanan dış oyun portuyla aynı yap."));
        Row(body,ButtonFor(UiLanguage.Text("Playit’i indir ve aç"),() => RunBusy(EnsureTunnelAgent),true),
            ButtonFor(UiLanguage.Text("Playit panelini aç"),() => Process.Start("https://playit.gg/account/tunnels")));
        Field(body,UiLanguage.Text("2. Playit’teki sayısal IPv4:port adresi"),tunnelAddress,"");
        Row(body,ButtonFor(UiLanguage.Text("Tünelle başlat"),() => RunBusy(StartTunneled),true),
            ButtonFor(UiLanguage.Text("Tünel adresini kopyala"),() => {
                string host; int port;
                ParseTunnelEndpoint(tunnelAddress.Text,out host,out port);
                CopyConnection(host+":"+port);
            }));
        tunnelStatus.AutoSize = true;
        tunnelStatus.MaximumSize = new Size(600,0);
        AddRow(body,tunnelStatus);
        Note(body,UiLanguage.Text("Oyuncular kopyalanan adresle katılır. Oyundaki Use Steam Relay seçeneğini kapalı tutun."));
        return new[]{direct,tunnel};
    }

    void LoadTunnelAddress()
    {
        try { tunnelAddress.Text = File.Exists(TunnelPreference) ? File.ReadAllText(TunnelPreference) : ""; }
        catch (InvalidOperationException) { tunnelAddress.Clear(); }
        catch (IOException) { tunnelAddress.Clear(); }
    }

    static void ParseTunnelEndpoint(string text,out string host,out int port)
    {
        var pieces = text.Trim().Split(':');
        IPAddress address;
        if (pieces.Length != 2 || pieces[0].Count(c => c == '.') != 3 ||
            !IPAddress.TryParse(pieces[0],out address) || address.AddressFamily != AddressFamily.InterNetwork ||
            !int.TryParse(pieces[1],out port) || port < 1 || port >= 65535)
            throw new InvalidOperationException(UiLanguage.Text("Playit panelindeki sayısal IPv4:port adresini gir. İkinci port için bir sonraki port kullanılacak."));
        host = address.ToString();
    }

    static bool PlayitVerified(string path)
    {
        if (!File.Exists(path)) return false;
        using (var stream = File.OpenRead(path))
        using (var sha = SHA256.Create())
            return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),PlayitHash,StringComparison.OrdinalIgnoreCase);
    }

    async Task EnsureTunnelAgent()
    {
        if (playit != null && !playit.HasExited) return;
        if (playit != null) { playit.Dispose(); playit = null; }
        string dir = Path.Combine(root,"Playit");
        string executable = Path.Combine(dir,"KnoxPlayit.exe");
        tunnelStatus.Text = UiLanguage.Text("Playit uygulaması hazırlanıyor…");
        try
        {
            await Task.Run(() => {
                Directory.CreateDirectory(dir);
                if (PlayitVerified(executable)) return;
                string temp = executable+".download";
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var client = new WorkshopClient()) client.DownloadFile(PlayitDownload,temp);
                    if (!PlayitVerified(temp)) throw new InvalidOperationException(UiLanguage.Text("Playit indirmesinin doğrulaması başarısız."));
                    if (File.Exists(executable)) File.Replace(temp,executable,null);
                    else File.Move(temp,executable);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            });
            foreach (var candidate in Process.GetProcessesByName("KnoxPlayit"))
            {
                try
                {
                    if (string.Equals(candidate.MainModule.FileName,executable,StringComparison.OrdinalIgnoreCase))
                    { playit = candidate; break; }
                }
                catch (System.ComponentModel.Win32Exception) {}
                catch (InvalidOperationException) {}
                candidate.Dispose();
            }
            if (playit == null) playit = Process.Start(new ProcessStartInfo(executable) { WorkingDirectory = dir, UseShellExecute = true });
            tunnelStatus.Text = UiLanguage.Text("Playit açıldı. İlk kurulumda Playit penceresindeki hesap bağlantısını tamamla.");
        }
        catch { tunnelStatus.Text = UiLanguage.Text("Playit başlatılamadı."); throw; }
    }

    async Task StartTunneled()
    {
        if (!File.Exists(Path.Combine(ServerDir,"StartServer64.bat")))
            throw new InvalidOperationException(UiLanguage.Text("Önce Sunucu sayfasından sunucuyu kur."));
        string host; int port;
        ParseTunnelEndpoint(tunnelAddress.Text,out host,out port);
        await EnsureTunnelAgent();
        File.WriteAllText(TunnelPreference,host+":"+port,Utf8);
        await StartServerWithNetwork(false,new[]{port,port+1});
        tunnelStatus.Text = UiLanguage.Text("Sunucu Playit portlarıyla başlatıldı • ") + host + ":" + port;
    }

    async Task StartDirect()
    {
        if (!File.Exists(Path.Combine(ServerDir,"StartServer64.bat")))
            throw new InvalidOperationException(UiLanguage.Text("Önce Sunucu sayfasından sunucuyu kur."));
        starting = true;
        RefreshState();
        try
        {
            int[] ports = CurrentPorts();
            if (!await HasFirewallRule(ports)) await Firewall();
        }
        catch (Exception e) { Log(UiLanguage.Text("Windows güvenlik duvarı: ")+e.Message); ShowPage(console); }
        try { await Map(false); }
        catch (Exception e) { network.Text = e.Message; Log(e.Message); }
        await StartServerWithNetwork(false,null);
    }

    static string FirewallRuleName(int[] ports)
    {
        return "KnoxLauncher Project Zomboid UDP " + string.Join("-",ports);
    }

    static async Task<bool> HasFirewallRule(int[] ports)
    {
        using (var proc = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe"),
            "advfirewall firewall show rule name=\""+FirewallRuleName(ports)+"\"") {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
        }))
        {
            await proc.StandardOutput.ReadToEndAsync();
            await Task.Run(() => proc.WaitForExit());
            return proc.ExitCode == 0;
        }
    }
}



