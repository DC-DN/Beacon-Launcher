using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

static class Entry
{
    [STAThread] static void Main(string[] args)
    {
        if (args.Length == 5 && args[0] == "--apply-update") { LauncherUpdate.Apply(args); return; }
        if (args.Length == 1 && args[0] == "--self-test") { try { Launcher.Test(); } catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; } return; }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var mutex = new System.Threading.Mutex(true,@"Local\KnoxLauncher",out first))
        {
            if (first)
            {
                do
                {
                    UiLanguage.Reopen = false;
                    UiLanguage.LoadPreference();
                    using (var window = new Launcher())
                    {
                        window.Shown += delegate { window.EnableWorkshopArtwork(); window.EnableLauncherUpdates(); };
                        if (!UiLanguage.PreviousBounds.IsEmpty) window.RestoreLanguageWindow();
                        Application.Run(window);
                    }
                } while (UiLanguage.Reopen);
            }
            else MessageBox.Show(UiLanguage.Text("Beacon Launcher zaten açık."),"Beacon Launcher");
        }
    }
}

sealed partial class Launcher : Form
{
    static readonly Color Background = Color.FromArgb(16,16,16);
    static readonly Color Chrome = Color.FromArgb(25,23,21);
    static readonly Color Surface = Color.FromArgb(35,32,29);
    static readonly Color Border = Color.FromArgb(67,60,53);
    static readonly Color Accent = Color.FromArgb(168,140,112);
    static readonly Color Ink = Color.FromArgb(233,228,221);
    static readonly Color Muted = Color.FromArgb(181,173,163);
    static readonly Color Ready = Color.FromArgb(183,215,166);
    static readonly Color Selection = Color.FromArgb(56,44,36);
    static readonly Color Hover = Color.FromArgb(46,41,36);
    static readonly Color InputSurface = Color.FromArgb(28,25,22);
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KnoxLauncher");
    readonly string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Zomboid");
    readonly TextBox memory = new TextBox(), folder = new TextBox(), profile = new TextBox(), branch = new TextBox(), log = new TextBox(),
        command = new TextBox(), workshop = new TextBox(), mods = new TextBox(), maps = new TextBox(),
        raw = new TextBox(), sandbox = new TextBox();
    readonly Label status = new Label(), network = new Label();
    readonly CheckBox auto = new ToggleCheckBox();
    readonly Panel workspace = new Panel(), sidebar = new Panel();
    readonly Label pageHeading = new Label();
    readonly Dictionary<Panel,Button> navigation = new Dictionary<Panel,Button>();
    Panel activePage;
    readonly TextBox joinPassword = new TextBox();
    readonly Label passwordStatus = new Label();
    string joinPasswordPath, lastJoinPassword;
    Action<bool> settingsMode;
    void SetSettingsMode(bool showRaw) { settingsMode(showRaw); }
    readonly Label lanDetails = new Label(), internetDetails = new Label(), portDetails = new Label();
    string lanIp, internetIp;
    int[] connectionPorts;
    Button copyLan, copyLanIp, copyInternet, copyInternetIp, copyPort, copyDirectPort, discoverInternet;
    readonly DataGridView settings = new DataGridView();
    readonly Panel home, configuration, sandboxPage, modPage, networkPage, filesPage, adminPage, console;
    readonly DataGridView sandboxGrid = new DataGridView();
    Button sandboxGroup, gameSandboxTab, modSandboxTab;
    bool showModSandbox;
    HashSet<string> gameSandboxKeys;
    static readonly HashSet<string> BaseSandboxGroups = new HashSet<string>(StringComparer.Ordinal) {
        "Genel","Basement","Map","ZombieLore","ZombieConfig","MultiplierConfig"
    };
    readonly List<string> sandboxGroups = new List<string>();
    string selectedSandboxGroup;
    readonly TextBox sandboxSearch = new TextBox();
    readonly Label sandboxStatus = new Label();
    readonly Dictionary<SandboxDocument.Setting,string> sandboxChanges = new Dictionary<SandboxDocument.Setting,string>();
    List<SandboxDocument.Setting> sandboxSettings = new List<SandboxDocument.Setting>();
    string sandboxSource;
    bool sandboxRaw, renderingSandbox;
    readonly List<Button> idleButtons = new List<Button>();
    readonly TextBox workshopQuery = new TextBox();
    readonly ListBox workshopList = new ListBox();
    readonly TextBox workshopFilter = new TextBox();
    readonly Label workshopStatus = new Label(), modTotals = new Label();
    readonly Dictionary<string,WorkshopItem> workshopCache = new Dictionary<string,WorkshopItem>();
    Button install, start, stop, send;
    Process server;
    bool busy, starting, stopping, loaded, serverReady, shutdownSlow;
    readonly Label serverIndicator = new StatusPill();
    string passwordPrompt;
    CheckBox secret;
    string configFile, sandboxFile, originalIni, originalSandbox;
    string Steam { get { return Path.Combine(root, "SteamCMD"); } }
    string ServerDir { get { return folder.Text.Trim(); } }

    public Launcher(string dataDirectory = null)
    {
        if (dataDirectory != null) data = dataDirectory;
        Text = "Beacon Launcher  |  Project Zomboid";
        Icon = Icon.ExtractAssociatedIcon(typeof(Launcher).Assembly.Location);
        MinimumSize = new Size(1000,720);
        Size = new Size(1240,840);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Background;
        ForeColor = Ink;

        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Controls.Add(shell);
        sidebar.Dock = DockStyle.Fill;
        sidebar.Margin = Padding.Empty;
        sidebar.BackColor = Chrome;
        shell.Controls.Add(sidebar,0,0);
        var brand = new Label { Text = "BEACON", Location = new Point(69,24), AutoSize = true,
            Font = new Font("Segoe UI Semibold",19), ForeColor = Ink };
        sidebar.Controls.Add(brand);
        var brandIcon = new PictureBox { Location = new Point(20,25), Size = new Size(38,38), SizeMode = PictureBoxSizeMode.Zoom, Image = Icon.ToBitmap() };
        brandIcon.Disposed += delegate { brandIcon.Image.Dispose(); };
        sidebar.Controls.Add(brandIcon);
        var authorCredit = new Label { Name = "authorCredit", Text = "Made By D-D", AutoSize = true,
            Font = new Font("Segoe UI Semibold",10), ForeColor = Ink };
        sidebar.Controls.Add(authorCredit);
        var versionCredit = new Label { Name = "versionCredit", Text = "v"+typeof(Launcher).Assembly.GetName().Version.ToString(2),
            AutoSize = true, ForeColor = Muted, Font = new Font("Segoe UI",9) };
        sidebar.Controls.Add(versionCredit);
        Action placeCredit = () => {
            authorCredit.Location = new Point(21,Math.Max(0,sidebar.ClientSize.Height-authorCredit.PreferredHeight-versionCredit.PreferredHeight-27));
            versionCredit.Location = new Point(21,authorCredit.Bottom+4);
        };
        sidebar.SizeChanged += delegate { placeCredit(); };
        placeCredit();
        sidebar.Controls.Add(new Label { Text = "Project Zomboid Launcher", Location = new Point(71,62), AutoSize = true, ForeColor = Muted, Font = new Font("Segoe UI",8.5f) });

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 1, RowCount = 2 };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute,148));
        main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        shell.Controls.Add(main,1,0);
        var header = new HeaderPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Chrome };
        pageHeading.AutoSize = true;
        pageHeading.Location = new Point(28,55);
        pageHeading.Font = new Font("Segoe UI Semibold",23);
        header.Controls.Add(pageHeading);
        var breadcrumb = new Label { AutoSize = false, Location = new Point(31,22), Height = 23, ForeColor = Muted, Font = new Font("Segoe UI",9), AutoEllipsis = true };
        header.Controls.Add(breadcrumb);
        Action updateBreadcrumb = () => { breadcrumb.Text = "Beacon / " + (string.IsNullOrWhiteSpace(profile.Text) ? UiLanguage.Text("Sunucu") : profile.Text); breadcrumb.Width = Math.Max(80,header.Width-275); };
        profile.TextChanged += delegate { updateBreadcrumb(); };
        header.SizeChanged += delegate { updateBreadcrumb(); };
        updateBreadcrumb();
        var statusRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Location = new Point(31,104),
            Margin = Padding.Empty, Padding = Padding.Empty };
        serverIndicator.AutoSize = true;
        serverIndicator.Font = new Font("Segoe UI Semibold",10);
        serverIndicator.Padding = new Padding(9,4,9,4);
        serverIndicator.Margin = new Padding(0,0,8,0);
        status.AutoSize = true;
        status.Margin = new Padding(0,4,0,0);
        status.ForeColor = Muted;
        statusRow.Controls.AddRange(new Control[]{serverIndicator,status});
        header.Controls.Add(statusRow);
        AddLanguagePicker(header);
        main.Controls.Add(header,0,0);
        workspace.Dock = DockStyle.Fill;
        workspace.Margin = Padding.Empty;
        main.Controls.Add(workspace,0,1);
        home = Page(UiLanguage.Text("Sunucu"));
        configuration = Page(UiLanguage.Text("Sunucu ayarları"));
        sandboxPage = Page(UiLanguage.Text("Sandbox ve mod ayarları"));
        modPage = Page(UiLanguage.Text("Modlar"));
        networkPage = Page(UiLanguage.Text("Ağ"));
        filesPage = Page(UiLanguage.Text("Dosyalar"));
        adminPage = Page(UiLanguage.Text("Yönetim"));
        console = Page(UiLanguage.Text("Konsol"));
        ShowPage(home);

        var h = LayoutFor(home);
        install = ButtonFor(UiLanguage.Text("Kur / Güncelle"),() => RunBusy(Install),true);
        start = ButtonFor(UiLanguage.Text("Başlat"),() => RunBusy(StartServer),true);
        stop = ButtonFor(UiLanguage.Text("Kaydet ve durdur"),Stop);
        var serverCard = BuildWorldControls(h);
        Row(serverCard,start,stop,install,ButtonFor(UiLanguage.Text("Launcher tercihlerini kaydet"),SavePreferences,true));

        var details = new DetailCards();
        AddRow(h,details);
        var connectionCard = AddCard(details,UiLanguage.Text("Sunucu bağlantı bilgileri"),230);
        copyLan = ButtonFor(UiLanguage.Text("Adresi kopyala"),() => CopyConnection(AddressWithPort(lanIp,connectionPorts)));
        copyLanIp = ButtonFor(UiLanguage.Text("IP’yi kopyala"),() => CopyConnection(lanIp));
        copyInternet = ButtonFor(UiLanguage.Text("Adresi kopyala"),() => CopyConnection(AddressWithPort(internetIp,connectionPorts)));
        copyInternetIp = ButtonFor(UiLanguage.Text("Dış IP’yi kopyala"),() => CopyConnection(internetIp));
        copyPort = ButtonFor(UiLanguage.Text("Oyun portu"),() => CopyConnection(connectionPorts[0].ToString()));
        copyPort.AccessibleDescription = UiLanguage.Text("Oyun portunu panoya kopyalar");
        copyDirectPort = ButtonFor(UiLanguage.Text("Doğrudan port"),() => CopyConnection(connectionPorts[1].ToString()));
        copyDirectPort.AccessibleDescription = UiLanguage.Text("Doğrudan bağlantı portunu panoya kopyalar");
        discoverInternet = ButtonFor(UiLanguage.Text("Dış IP’yi öğren"),ReadInternetIp);
        ConnectionRow(connectionCard,lanDetails,copyLan,copyLanIp);
        ConnectionRow(connectionCard,internetDetails,copyInternet,copyInternetIp,discoverInternet);
        ConnectionRow(connectionCard,portDetails,copyPort,copyDirectPort);
        var accessCard = AddCard(details,UiLanguage.Text("Oyuncu erişimi"),196);
        details.ArrangeCards();
        Field(accessCard,UiLanguage.Text("Sunucuya giriş şifresi"),joinPassword,"");
        joinPassword.UseSystemPasswordChar = true;
        var revealPassword = new CheckBox { Text = UiLanguage.Text("Şifreyi göster"), AutoSize = true, Margin = new Padding(7,9,7,4) };
        revealPassword.CheckedChanged += delegate { joinPassword.UseSystemPasswordChar = !revealPassword.Checked; };
        passwordStatus.AutoSize = true;
        passwordStatus.ForeColor = Muted;
        passwordStatus.Margin = new Padding(5,9,4,0);
        Row(accessCard,ButtonFor(UiLanguage.Text("Şifreyi kaydet"),SaveJoinPassword,true),revealPassword,passwordStatus);
        var installCard = AddCard(h,UiLanguage.Text("Kurulum tercihleri"),420);
        Field(installCard,UiLanguage.Text("Sunucu dosyalarının konumu"),folder,Path.Combine(root,"DedicatedServer"));
        Row(installCard,ButtonFor(UiLanguage.Text("Klasör seç"),Browse,true),ButtonFor(UiLanguage.Text("Sunucu klasörünü aç"),() => OpenFolder(ServerDir),true),
            ButtonFor(UiLanguage.Text("Zomboid veri klasörünü aç"),() => OpenFolder(data)));
        Field(installCard,UiLanguage.Text("Sunucu profil adı  •  harf, rakam, _ ve -"),profile,"servertest");
        Field(installCard,UiLanguage.Text("Steam dalı  •  kararlı sürüm için boş bırak, Build 41 için legacy41"),branch,"");
        Field(installCard,UiLanguage.Text("Java azami bellek  •  GB"),memory,"6");
        Section(h,UiLanguage.Text("İlk çalıştırma"));
        var firstRunHelp = new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(4,5,4,12),
            Text = UiLanguage.Text("Kurulumdan sonra Başlat’a bas. İlk açılışta yönetici parolası istenirse Konsol’da parolayı gir ve onayla.") };
        AddRow(h,firstRunHelp);
        AddRow(h,new Panel { Height = 26, Width = 1, Margin = Padding.Empty });
        h.SizeChanged += delegate { firstRunHelp.MaximumSize = new Size(Math.Max(180,h.ClientSize.Width-h.Padding.Horizontal-32),0); };
        h.Layout += delegate {
            int contentHeight = h.GetRowHeights().Sum() + h.Padding.Vertical;
            if (h.AutoScrollMinSize.Height != contentHeight) h.AutoScrollMinSize = new Size(0,contentHeight);
        };

        var c = LayoutFor(configuration);
        Section(c,UiLanguage.Text("Profil dosyaları"));
        Row(c,ButtonFor(UiLanguage.Text("Ayarları kaydet"),SaveConfig,true),
            ButtonFor(UiLanguage.Text("Profil dosyalarını aç"),() => OpenFolder(Path.Combine(data,"Server"))));
        Note(c,UiLanguage.Text("Liste ve ham INI aynı dosyayı düzenler. Kaydetmeden önce kullanmak istediğin görünümü seç. Modlara ait üç alan Modlar sekmesinden kaydedilir."));
        var editor = new Panel { Dock = DockStyle.Fill, MinimumSize = new Size(0,230), BackColor = Chrome, Padding = new Padding(8) };
        var gridPage = new Panel { Dock = DockStyle.Fill, BackColor = Chrome };
        var rawPage = new Panel { Dock = DockStyle.Fill, BackColor = Chrome, Visible = false };
        Button listTab = ButtonFor(UiLanguage.Text("Ayar listesi"),() => SetSettingsMode(false));
        Button rawTab = ButtonFor(UiLanguage.Text("Ham INI"),() => SetSettingsMode(true));
        Action<bool> selectMode = showRaw => {
            raw.Tag = showRaw;
            gridPage.Visible = !showRaw;
            rawPage.Visible = showRaw;
            SelectPill(listTab,!showRaw);
            SelectPill(rawTab,showRaw);
        };
        settingsMode = selectMode;
        Row(c,listTab,rawTab);
        editor.Controls.Add(gridPage);
        editor.Controls.Add(rawPage);
        c.Controls.Add(editor,0,c.RowCount++);
        c.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        SetSettingsMode(false);
        settings.Dock = DockStyle.Fill;
        settings.AllowUserToAddRows = false;
        settings.AllowUserToDeleteRows = false;
        settings.RowHeadersVisible = false;
        settings.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        ThemeGrid(settings);
        settings.DefaultCellStyle.BackColor = Surface;
        settings.DefaultCellStyle.ForeColor = Ink;
        settings.Columns.Add("key",UiLanguage.Text("Ayar"));
        settings.Columns.Add("value",UiLanguage.Text("Değer"));
        settings.Columns[0].ReadOnly = true;
        settings.CellClick += (sender,e) => {
            if (e.RowIndex >= 0 && e.ColumnIndex == 1) ToggleSetting(settings.Rows[e.RowIndex].Cells[1]);
        };
        settings.KeyDown += (sender,e) => {
            if (e.KeyCode == Keys.Space && ToggleSetting(settings.CurrentCell)) e.SuppressKeyPress = true;
        };
        gridPage.Controls.Add(settings);
        Editor(raw,rawPage);
        BuildSandboxPage();
        BuildFilesPage();
        BuildAdminPage();


        var m = LayoutFor(modPage,true);
        Section(m,"Steam Workshop");
        BuildCollectionImport(m);
        Field(m,UiLanguage.Text("Ekli modlarda ara • mod adı veya Workshop ID"),workshopFilter,"");
        workshopFilter.TextChanged += delegate { RenderWorkshopList(); };
        RenderWorkshopList();
        workshopList.Dock = DockStyle.Top;
        workshopList.Height = 274;
        workshopList.DrawMode = DrawMode.OwnerDrawFixed;
        workshopList.ItemHeight = 66;
        workshopList.BorderStyle = BorderStyle.None;
        workshopList.DrawItem += DrawWorkshopItem;
        workshopList.IntegralHeight = false;
        workshopList.BackColor = Surface;
        workshopList.ForeColor = Ink;
        AddRow(m,workshopList);
        Row(m,ButtonFor(UiLanguage.Text("Mod ekle"),OpenModSearch,true),
            ButtonFor(UiLanguage.Text("Seçili öğeyi kaldır"),RemoveWorkshop,true),
            ButtonFor(UiLanguage.Text("Modları kaydet"),SaveMods,true));
        Row(m,ButtonFor(UiLanguage.Text("Modları kontrol et ve güncelle"),() => RunBusy(CheckAndUpdateWorkshop),true),
            ButtonFor(UiLanguage.Text("Mod dosyalarını aç"),OpenSelectedWorkshopFolder));
        workshopStatus.AutoSize = true;
        workshopStatus.MaximumSize = new Size(750,0);
        AddRow(m,workshopStatus);
        modTotals.AutoSize = true;
        modTotals.ForeColor = Accent;
        modTotals.Margin = new Padding(4,8,4,5);
        AddRow(m,modTotals);
        mods.TextChanged += delegate { RefreshModTotals(); };
        RefreshModTotals();
        workshop.TextChanged += delegate { RenderWorkshopList(); };
        Multi(m,UiLanguage.Text("Etkin mod kimlikleri  •  yükleme sırası"),mods,68);
        Row(m,ButtonFor(UiLanguage.Text("Yükleme sırasını otomatik düzenle"),() => RunBusy(SortMods),true));
        Multi(m,UiLanguage.Text("Haritalar  •  yükleme sırası"),maps,49);
        Row(m,ButtonFor(UiLanguage.Text("Workshop dosyalarını aç"),() => OpenFolder(Path.Combine(ServerDir,"steamapps","workshop","content","108600"))),
            ButtonFor(UiLanguage.Text("Yerel mod klasörü"),() => OpenFolder(Path.Combine(data,"mods"))));
        Note(m,UiLanguage.Text("Sunucu Workshop öğelerini başlarken indirir. Workshop güncellemeleri düzenlenmiş dosyaların üstüne yazabilir. Bir modun yerel kopyasını kullanırken oyuncuların mod içeriği sunucuyla eşleşmelidir."));

        var networkTabs = BuildHostTabs(networkPage);
        var n = LayoutFor(networkTabs[0],true);
        Row(n,ButtonFor(UiLanguage.Text("Statik IP ile başlat"),() => RunBusy(StartDirect),true));
        Note(n,UiLanguage.Text("Launcher Windows güvenlik duvarı iznini ve modem UPnP eşlemesini ayarlamayı dener. Windows ilk izin için yönetici onayı isteyebilir."));
        Section(n,UiLanguage.Text("UDP port yönlendirme"));
        Note(n,UiLanguage.Text("Portlar profilin DefaultPort ve UDPPort ayarlarından okunur. Varsayılan değerler 16261 ve 16262. Modemde UPnP açık olmalı. CGNAT veya çift NAT varsa modem eşlemesi tek başına internet erişimi sağlamayabilir."));
        auto.Text = UiLanguage.Text("Sunucu başlarken UPnP eşlemesi oluştur");
        auto.AutoSize = false;
        auto.Size = new Size(430,34);
        auto.Margin = new Padding(4,12,4,12);
        AddRow(n,auto);
        Row(n,ButtonFor(UiLanguage.Text("UPnP ile portları aç"),() => RunBusy(() => Map(false)),true),
            ButtonFor(UiLanguage.Text("UPnP eşlemelerini kaldır"),() => RunBusy(() => Map(true)),true),
            ButtonFor(UiLanguage.Text("Windows güvenlik duvarına izin ekle"),() => RunBusy(Firewall),true));
        network.AutoSize = true;
        network.MaximumSize = new Size(750,0);
        network.Margin = new Padding(4,15,4,10);
        AddRow(n,network);
        Note(n,UiLanguage.Text("Güvenlik duvarı düğmesi Windows yönetici onayı ister. Oyuncular oyun içindeki sunucu listesine WAN adresini ve oyun portunu ekleyebilir. Aynı ağdaki oyuncular yerel adresi kullanabilir."));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(7), BackColor = Background };
        command.Width = 430;
        Style(command);
        secret = new CheckBox { Text = UiLanguage.Text("Gizli giriş"), AutoSize = true };
        secret.CheckedChanged += delegate { command.UseSystemPasswordChar = secret.Checked; };
        send = ButtonFor(UiLanguage.Text("Gönder"),SendCommand);
        command.KeyDown += (s,e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Guard(SendCommand); } };
        top.Controls.AddRange(new Control[] {command,secret,send});
        var consoleLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        consoleLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        consoleLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        consoleLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        top.AutoSize = true;
        top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        top.WrapContents = false;
        console.Controls.Add(consoleLayout);
        Editor(log,consoleLayout);
        log.BackColor = InputSurface;
        console.Padding = new Padding(22,16,22,16);
        log.Margin = Padding.Empty;
        log.ReadOnly = true;
        consoleLayout.SetCellPosition(log,new TableLayoutPanelCellPosition(0,0));
        consoleLayout.Controls.Add(top,0,1);
        folder.TextChanged += delegate { fileDirectory = null; };
        profile.TextChanged += delegate { ClearProfileConfig(); sandboxFile = null; ++sandboxLoadRequest; sandboxLoading = false; ++sandboxMetadataRequest; RefreshConnectionDetails(); LoadTunnelAddress(); LoadJoinPassword(); RefreshWorldControls(); };
        DarkScrollbars(this);
        LoadPreferences();
        if (ValidProfileName(profile.Text.Trim()) && IsArchivedWorld(profile.Text.Trim()))
            profile.Text = WorldNames().FirstOrDefault() ?? "";
        CaptureLanguageWindowPreferences();
        LoadTunnelAddress();
        LoadJoinPassword();
        RefreshConnectionDetails();
        RefreshState();
        FormClosing += (s,e) => {
            if (busy || Running) {
                e.Cancel = true;
                MessageBox.Show(this,UiLanguage.Text("Kapatmadan önce işlemin bitmesini bekle ve çalışan sunucuyu durdur."),Text);
            }
        };
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int enabled = 1;
        DwmSetWindowAttribute(Handle,20,ref enabled,sizeof(int));
    }

    Panel Page(string title)
    {
        var page = new Panel { Text = title, BackColor = Background, ForeColor = Ink, Dock = DockStyle.Fill, Visible = false };
        workspace.Controls.Add(page);
        var button = ButtonFor(title,() => ShowPage(page));
        button.AutoSize = false;
        button.Size = new Size(222,44);
        button.Location = new Point(14,112 + navigation.Count * 50 + (navigation.Count >= 4 ? 18 : 0));
        button.Font = new Font("Segoe UI",9.5f);
        if (navigation.Count == 2) button.Text = UiLanguage.Text("Sandbox ve modlar");
        button.TextAlign = ContentAlignment.MiddleLeft;
        button.AutoEllipsis = false;
        button.Padding = new Padding(14,0,9,0);
        ((SoftButton)button).NavigationItem = true;
        ((SoftButton)button).NavigationIcon = navigation.Count;
        button.FlatAppearance.BorderSize = 0;
        sidebar.Controls.Add(button);
        navigation.Add(page,button);
        return page;
    }
    void ShowPage(Panel page)
    {
        if (activePage == page) return;
        bool animate = activePage != null && Visible;
        FinishPageMotion();
        if (activePage != null) activePage.Hide();
        activePage = page;
        if (page == home && copyLan != null)
        {
            RefreshConnectionDetails();
            if (!joinPassword.Modified) LoadJoinPassword();
        }
        pageHeading.Text = page.Text;
        page.Show();
        if ((page == configuration || page == modPage) && !loaded) Guard(LoadSavedProfileIfAvailable);
        if (page == sandboxPage && sandboxFile == null && !sandboxLoading) Guard(LoadSandbox);
        if (page == filesPage && fileDirectory == null) Guard(() => BrowseFileRoot(ServerDir));
        if (page == adminPage) LoadPlayers();
        foreach (var item in navigation) SelectPill(item.Value,item.Key == page);
        if (animate) AnimatePage(page);
    }
    static TableLayoutPanel LayoutFor(Panel page,bool contentSized = false)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 1, Padding = new Padding(27,18,27,20) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        if (contentSized)
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
            layout.Dock = DockStyle.Top;
            layout.AutoScroll = false;
            layout.AutoSize = true;
            layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            scroll.Controls.Add(layout);
            bool refreshQueued = false;
            Action refreshScroll = () => {
                if (refreshQueued || !scroll.Visible || !scroll.IsHandleCreated) return;
                refreshQueued = true;
                scroll.BeginInvoke((Action)(() => {
                    refreshQueued = false;
                    if (scroll.IsDisposed) return;
                    Point position = scroll.AutoScrollPosition;
                    scroll.AutoScroll = false;
                    scroll.AutoScroll = true;
                    scroll.PerformLayout();
                    scroll.AutoScrollPosition = new Point(-position.X,-position.Y);
                }));
            };
            scroll.VisibleChanged += delegate { refreshScroll(); };
            page.SizeChanged += delegate { refreshScroll(); };
            page.Controls.Add(scroll);
        }
        else page.Controls.Add(layout);
        return layout;
    }
    static void AddRow(TableLayoutPanel parent,Control control)
    {
        int index = parent.RowCount++;
        parent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        parent.Controls.Add(control,0,index);
    }
    static void Section(TableLayoutPanel parent,string text)
    {
        AddRow(parent,new Label { Text = text, Font = new Font("Segoe UI Semibold",15), ForeColor = Ink, AutoSize = true, Margin = new Padding(3,8,3,8) });
    }
    static void Note(TableLayoutPanel parent,string text)
    {
        var label = new Label {Text = text, AutoSize = true, MaximumSize = new Size(710,0), ForeColor = Muted, Margin = new Padding(4,5,4,9)};
        AddRow(parent,label);
        parent.SizeChanged += delegate {
            label.MaximumSize = new Size(Math.Max(100,parent.ClientSize.Width-parent.Padding.Horizontal-label.Margin.Horizontal),0);
        };
    }
    void BuildSandboxPage()
    {
        var layout = LayoutFor(sandboxPage);
        Row(layout,ButtonFor(UiLanguage.Text("Sandbox ayarlarını kaydet"),SaveSandbox,true),
            ButtonFor(UiLanguage.Text("Ayar listesi / Ham Lua"),SwitchSandboxView),
            ButtonFor(UiLanguage.Text("Profil klasörünü aç"),() => OpenFolder(Path.Combine(data,"Server"))));
        gameSandboxTab = ButtonFor(UiLanguage.Text("Oyun ayarları"),() => SelectSandboxScope(false));
        modSandboxTab = ButtonFor(UiLanguage.Text("Mod ayarları"),() => SelectSandboxScope(true));
        Row(layout,gameSandboxTab,modSandboxTab);
        SelectPill(gameSandboxTab,true);
        SelectPill(modSandboxTab,false);
        sandboxStatus.AutoSize = true;
        sandboxStatus.MaximumSize = new Size(720,0);
        AddRow(layout,sandboxStatus);
        Note(layout,UiLanguage.Text("Modlar, sunucu ayarlarını SandboxVars dosyasına yazdıktan sonra burada görünür."));
        Field(layout,UiLanguage.Text("Ayar veya açıklama ara"),sandboxSearch,"");
        sandboxGroup = ButtonFor(UiLanguage.Text("Tüm gruplar  ⌄"),() => ShowDarkChoices(sandboxGroup,new Point(0,sandboxGroup.Height),sandboxGroups.Select(UiLanguage.Text),index => {
            selectedSandboxGroup = sandboxGroups[index];
            sandboxGroup.Text = UiLanguage.Text(selectedSandboxGroup) + "  ⌄";
            RenderSandbox();
        }));
        AddRow(layout,sandboxGroup);
        var area = new Panel { Dock = DockStyle.Fill, MinimumSize = new Size(0,200) };
        layout.Controls.Add(area,0,layout.RowCount++);
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        sandboxGrid.Dock = DockStyle.Fill;
        sandboxGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        sandboxGrid.AllowUserToAddRows = sandboxGrid.AllowUserToDeleteRows = false;
        sandboxGrid.RowHeadersVisible = false;
        ThemeGrid(sandboxGrid);
        sandboxGrid.Columns.Add("setting",UiLanguage.Text("Ayar"));
        sandboxGrid.Columns.Add("description",UiLanguage.Text("Açıklama"));
        sandboxGrid.Columns.Add("value",UiLanguage.Text("Değer"));
        sandboxGrid.Columns[0].ReadOnly = sandboxGrid.Columns[1].ReadOnly = true;
        sandboxGrid.Columns[0].FillWeight = 32;
        sandboxGrid.Columns[1].FillWeight = 45;
        sandboxGrid.Columns[2].FillWeight = 23;
        sandboxGrid.Columns[1].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        sandboxGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        // Measure only visible rows; full-table autosizing would block large mod lists.
        sandboxGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        sandboxGrid.RowTemplate.MinimumHeight = 42;
        sandboxGrid.CellClick += (sender,e) => {
            if (e.RowIndex >= 0 && e.ColumnIndex == 2) ActivateSandboxCell(sandboxGrid.Rows[e.RowIndex].Cells[2]);
        };
        sandboxGrid.KeyDown += (sender,e) => {
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && ActivateSandboxCell(sandboxGrid.CurrentCell))
                e.Handled = e.SuppressKeyPress = true;
        };
        sandboxGrid.CellValueChanged += (sender,e) => {
            if (renderingSandbox || e.RowIndex < 0 || e.ColumnIndex != 2) return;
            var row = sandboxGrid.Rows[e.RowIndex];
            var setting = (SandboxDocument.Setting)row.Tag;
            string literal = Convert.ToString(row.Cells[2].Value).Trim();
            if (literal == setting.Literal) sandboxChanges.Remove(setting);
            else sandboxChanges[setting] = literal;
        };
        sandboxSearch.TextChanged += delegate { RenderSandbox(); };

        sandboxGrid.ScrollBars = ScrollBars.None;
        var sandboxTable = new Panel { Dock = DockStyle.Fill, BackColor = Chrome };
        sandboxTable.Controls.Add(sandboxGrid);
        sandboxTable.Controls.Add(new GridScrollTrack(sandboxGrid));
        area.Controls.Add(sandboxTable);
        Editor(sandbox,area);
        sandbox.Hide();
    }

    int sandboxLoadRequest;
    bool sandboxLoading;
    async void LoadSandbox()
    {
        int request = ++sandboxLoadRequest;
        string target = Path.Combine(data,"Server",Profile+"_SandboxVars.lua"), serverDirectory = ServerDir;
        sandboxLoading = true;
        sandboxGrid.Enabled = sandbox.Enabled = false;
        sandboxStatus.Text = UiLanguage.English ? "Loading settings…" : "Ayarlar yükleniyor…";
        try
        {
            var result = await Task.Run(() => new {
                Source = File.Exists(target) ? File.ReadAllText(target) : "",
                Keys = ReadGameSandboxKeys(serverDirectory)
            });
            if (IsDisposed || Disposing || request != sandboxLoadRequest || ServerDir != serverDirectory ||
                target != Path.Combine(data,"Server",Profile+"_SandboxVars.lua")) return;
            sandboxFile = target;
            originalSandbox = result.Source;
            gameSandboxKeys = result.Keys;
            ResetSandboxSource(originalSandbox);
            if (sandboxRaw) sandboxStatus.Text = UiLanguage.Text("Ham Lua • ") + Path.GetFileName(sandboxFile);
        }
        catch (Exception error)
        {
            if (!IsDisposed && !Disposing && request == sandboxLoadRequest)
            {
                sandboxStatus.Text = UiLanguage.English ? "Settings could not be loaded. Reopen this tab to retry." : "Ayarlar yüklenemedi. Tekrar denemek için sekmeyi yeniden aç.";
                Log(error.Message);
            }
        }
        finally
        {
            if (request == sandboxLoadRequest && !IsDisposed && !Disposing)
            {
                sandboxLoading = false;
                sandboxGrid.Enabled = sandbox.Enabled = true;
            }
        }
    }

    void ResetSandboxSource(string source)
    {
        sandboxSource = source;
        sandbox.Text = source;
        sandboxChanges.Clear();
        sandboxSettings = SandboxDocument.Read(source);
        RebuildSandboxGroups();
        LocalizeSandboxSettings();
    }

    static HashSet<string> ReadGameSandboxKeys(string serverDirectory)
    {
        string path = Path.Combine(serverDirectory,"media","lua","shared","Sandbox","Apocalypse.lua");
        if (!File.Exists(path)) return null;
        string preset = Regex.Replace(File.ReadAllText(path),@"(?m)^return[ \t]*\{","SandboxVars = {",RegexOptions.None);
        var keys = SandboxDocument.Read(preset);
        return keys.Count == 0 ? null : new HashSet<string>(keys.Select(item => item.Group + "/" + item.Key),StringComparer.Ordinal);
    }

    bool IsGameSandboxSetting(SandboxDocument.Setting setting)
    {
        if (gameSandboxKeys != null) return gameSandboxKeys.Contains(setting.Group + "/" + setting.Key);
        return BaseSandboxGroups.Contains(setting.Group.Split('/')[0].Trim());
    }

    IEnumerable<SandboxDocument.Setting> ActiveSandboxScope()
    {
        return sandboxSettings.Where(item => IsGameSandboxSetting(item) != showModSandbox);
    }

    void SelectSandboxScope(bool modsOnly)
    {
        showModSandbox = modsOnly;
        selectedSandboxGroup = null;
        SelectPill(gameSandboxTab,!modsOnly);
        SelectPill(modSandboxTab,modsOnly);
        RebuildSandboxGroups();
        RenderSandbox();
    }

    void RebuildSandboxGroups()
    {
        sandboxGroups.Clear();
        sandboxGroups.Add(UiLanguage.Text("Tüm gruplar"));
        sandboxGroups.AddRange(ActiveSandboxScope().Select(x => x.Group).Distinct());
        if (!sandboxGroups.Contains(selectedSandboxGroup)) selectedSandboxGroup = sandboxGroups[0];
        sandboxGroup.Text = UiLanguage.Text(selectedSandboxGroup) + "  ⌄";
        RenderSandbox();
    }

    void RenderSandbox()
    {
        if (renderingSandbox || sandboxRaw) return;
        sandboxGrid.EndEdit();
        renderingSandbox = true;
        sandboxGrid.SuspendLayout();
        try
        {
            int firstRow = Math.Max(0,sandboxGrid.FirstDisplayedScrollingRowIndex);
            string selectedKey = sandboxGrid.CurrentRow == null ? null : Convert.ToString(sandboxGrid.CurrentRow.Cells[0].Value);
            var rows = new List<DataGridViewRow>();
            string group = selectedSandboxGroup;
            string query = sandboxSearch.Text.Trim();
            foreach (var setting in ActiveSandboxScope().Where(item =>
                (group == null || group == UiLanguage.Text("Tüm gruplar") || item.Group == group) &&
                (query.Length == 0 || (item.Key + " " + item.Group + " " + item.Description)
                    .IndexOf(query,StringComparison.CurrentCultureIgnoreCase) >= 0)))
            {
                string value;
                if (!sandboxChanges.TryGetValue(setting,out value)) value = setting.Literal;
                var row = (DataGridViewRow)sandboxGrid.RowTemplate.Clone();
                row.CreateCells(sandboxGrid,setting.Key,setting.Description,value);
                row.Tag = setting;

                if (setting.Literal == "true" || setting.Literal == "false")
                {
                    var cell = new ToggleCell();
                    row.Cells[2] = cell;
                    cell.Value = value;
                    cell.ReadOnly = true;
                }
                else if (setting.Choices.ContainsKey(value))
                {
                    var cell = new SandboxChoiceCell();
                    row.Cells[2] = cell;
                    cell.ReadOnly = true;
                    cell.Value = value;
                }
                ApplySettingTooltip(row, SandboxTooltip(setting));
                rows.Add(row);
            }
            sandboxGrid.Rows.Clear();
            sandboxGrid.Rows.AddRange(rows.ToArray());
            var selected = rows.FirstOrDefault(r => Convert.ToString(r.Cells[0].Value) == selectedKey);
            if (selected != null) sandboxGrid.CurrentCell = selected.Cells[2];
            if (rows.Count > 0) sandboxGrid.FirstDisplayedScrollingRowIndex = Math.Min(firstRow,rows.Count-1);
        }
        finally
        {
            sandboxGrid.ResumeLayout();
            renderingSandbox = false;
        }
        sandboxStatus.Text = string.IsNullOrEmpty(sandboxSource) ? UiLanguage.Text("Profilin Sandbox dosyası henüz oluşmadı.") :
            sandboxSettings.Count == 0 ? UiLanguage.Text("Bu Lua biçimi için Ham Lua görünümünü kullan.") :
            sandboxGrid.Rows.Count + " / " + ActiveSandboxScope().Count() + UiLanguage.Text(" ayar");
    }

    bool ActivateSandboxCell(DataGridViewCell cell)
    {
        if (ToggleSetting(cell)) return true;
        if (!(cell is SandboxChoiceCell)) return false;
        var setting = (SandboxDocument.Setting)cell.OwningRow.Tag;
        var options = setting.Choices.ToArray();
        var bounds = sandboxGrid.GetCellDisplayRectangle(cell.ColumnIndex,cell.RowIndex,true);
        ShowDarkChoices(sandboxGrid,new Point(bounds.Left,bounds.Bottom),options.Select(option => option.Value),
            index => cell.Value = options[index].Key);
        return true;
    }

    string EditedSandbox()
    {
        if (sandboxRaw) return sandbox.Text;
        sandboxGrid.EndEdit();
        return SandboxDocument.Apply(sandboxSource ?? "",sandboxChanges);
    }

    void SwitchSandboxView()
    {
        string source = EditedSandbox();
        sandboxRaw = !sandboxRaw;
        sandboxGrid.Parent.Visible = !sandboxRaw;
        sandbox.Visible = sandboxRaw;
        sandboxGroup.Enabled = sandboxSearch.Enabled = gameSandboxTab.Enabled = modSandboxTab.Enabled = !sandboxRaw;
        ResetSandboxSource(source);
        if (sandboxRaw) sandboxStatus.Text = UiLanguage.Text("Ham Lua • ") + Path.GetFileName(sandboxFile);
    }

    void SaveSandbox()
    {
        if (sandboxLoading) return;
        string target = Path.Combine(data,"Server",Profile+"_SandboxVars.lua");
        if (sandboxFile != target || !File.Exists(target))
            throw new InvalidOperationException(UiLanguage.Text("Önce bu profilin Sandbox dosyasını diskten yükle."));
        if (File.ReadAllText(target) != originalSandbox)
        {
            if (ConfirmReloadSettings()) LoadSandbox();
            return;
        }
        string updated = EditedSandbox();
        if (updated != originalSandbox) WriteBackup(target,updated);
        originalSandbox = updated;
        ResetSandboxSource(updated);
        sandboxStatus.Text = UiLanguage.Text("Sandbox ayarları kaydedildi.");
    }

    static readonly HashSet<string> TextSettings = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "ChatStreams","ServerWelcomeMessage","PublicName","PublicDescription","Password","RCONPassword",
        "DiscordToken","DiscordChannel","DiscordChannelID","SpawnPoint","SpawnRegions",
        "ServerPlayerID","ServerName","LoginQueueMessage","Map","Mods","WorkshopItems","OpenID",
        "ResetID","ServerBrowserAnnouncedIP"
    };

    void AddSettingRow(string key,string value,string description = "")
    {
        int index = settings.Rows.Add(key,value);
        var row = settings.Rows[index];
        bool state;
        if (!TextSettings.Contains(key) && bool.TryParse(value,out state))
        {
            var cell = new ToggleCell();
            row.Cells[1] = cell;
            cell.Value = value;
            cell.ReadOnly = true;
        }
        ApplySettingTooltip(row, ServerTooltip(key,description));
    }
    static void ApplySettingTooltip(DataGridViewRow row,string tooltip)
    {
        foreach (DataGridViewCell cell in row.Cells) cell.ToolTipText = tooltip;
    }

    static Dictionary<string,string> IniDescriptions(string source)
    {
        var descriptions = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var comments = new List<string>();
        foreach (string line in Regex.Split(source,@"\r?\n"))
        {
            string text = line.Trim();
            if (text.StartsWith("#") || text.StartsWith(";"))
            {
                string comment = text.Substring(1).Trim();
                if (comment.Length > 0) comments.Add(comment);
                continue;
            }
            Match entry = Regex.Match(text,@"^([A-Za-z0-9_.-]+)\s*=");
            if (entry.Success && comments.Count > 0)
                descriptions[entry.Groups[1].Value] = string.Join(Environment.NewLine,comments);
            comments.Clear();
        }
        return descriptions;
    }

    static string ServerTooltip(string key,string description)
    {
        var fallback = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"UDPPort",UiLanguage.Text("Oyuncuların doğrudan UDP bağlantısı için kullanılan ikinci sunucu portu.")},
            {"DefaultPort",UiLanguage.Text("Oyuncuların sunucuyu eklerken girdiği ana bağlantı portu.")},
            {"DenyLoginOnOverloadedServer",UiLanguage.Text("Sunucu aşırı yük altındayken yeni oyuncu bağlantılarını reddeder.")},
            {"Password",UiLanguage.Text("Oyuncuların sunucuya katılmak için girdiği ortak şifre. Boş bırakılırsa giriş şifresi istenmez.")}
        };
        string help;
        if (fallback.TryGetValue(key,out help))
            description = string.IsNullOrWhiteSpace(description) ? help : help + Environment.NewLine + description;
        return key + Environment.NewLine + (string.IsNullOrWhiteSpace(description) ? UiLanguage.Text("Profil dosyasında açıklama yok.") : description);
    }

    static string SandboxTooltip(SandboxDocument.Setting setting)
    {
        string title = UiLanguage.Text(setting.Group) + " / " + setting.Key;
        if (!string.IsNullOrWhiteSpace(setting.Description)) return title + Environment.NewLine + setting.Description;
        if (setting.Choices.Count > 0)
            return title + Environment.NewLine + string.Join(Environment.NewLine,setting.Choices.Select(x => x.Key + " = " + x.Value));
        return title + Environment.NewLine + UiLanguage.Text("Sandbox dosyasında açıklama yok.");
    }
    static bool ToggleSetting(DataGridViewCell cell)
    {
        if (!(cell is ToggleCell)) return false;
        cell.Value = bool.Parse(Convert.ToString(cell.Value)) ? "false" : "true";
        return true;
    }
    static void DrawSwitch(Graphics graphics,int x,int y,bool enabled,bool available)
    {
        var previous = graphics.SmoothingMode;
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var track = new SolidBrush(enabled && available ? Accent : Border))
        using (var knob = new SolidBrush(enabled && available ? Background : Muted))
        {
            graphics.FillEllipse(track,x,y,18,18);
            graphics.FillRectangle(track,x+9,y,16,18);
            graphics.FillEllipse(track,x+16,y,18,18);
            graphics.FillEllipse(knob,x+(enabled ? 18 : 2),y+2,14,14);
        }
        graphics.SmoothingMode = previous;
    }
    sealed class ToggleCell : DataGridViewTextBoxCell
    {
        protected override void Paint(Graphics graphics,Rectangle clipBounds,Rectangle cellBounds,int rowIndex,
            DataGridViewElementStates state,object value,object formattedValue,string errorText,DataGridViewCellStyle style,
            DataGridViewAdvancedBorderStyle border,DataGridViewPaintParts parts)
        {
            base.Paint(graphics,clipBounds,cellBounds,rowIndex,state,value,formattedValue,errorText,style,border,
                parts & ~DataGridViewPaintParts.ContentForeground);
            if ((parts & DataGridViewPaintParts.ContentForeground) == 0) return;
            bool enabled;
            if (!bool.TryParse(Convert.ToString(value),out enabled)) return;
            DrawSwitch(graphics,cellBounds.Left+10,cellBounds.Top+(cellBounds.Height-18)/2,enabled,true);
            var label = new Rectangle(cellBounds.Left+52,cellBounds.Top,Math.Max(0,cellBounds.Width-52),cellBounds.Height);
            TextRenderer.DrawText(graphics,enabled ? UiLanguage.Text("Açık") : UiLanguage.Text("Kapalı"),style.Font,label,enabled ? Ink : Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }
    sealed class ToggleCheckBox : CheckBox
    {
        public ToggleCheckBox() { Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
            DrawSwitch(e.Graphics,4,(Height-18)/2,Checked,Enabled);
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(46,0,Width-46,Height),Enabled ? Ink : Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);
        }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    }
    static void ThemeGrid(DataGridView grid)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.BackgroundColor = Surface;
        grid.DefaultCellStyle.BackColor = Surface;
        grid.DefaultCellStyle.ForeColor = Ink;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Border;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.DefaultCellStyle.Padding = new Padding(10,4,8,4);
        grid.ColumnHeadersDefaultCellStyle.BackColor = Chrome;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Chrome;
        grid.ColumnHeadersHeight = 42;
        grid.RowTemplate.Height = 42;
        grid.DefaultCellStyle.SelectionBackColor = Selection;
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Surface;
    }
    static void Style(TextBox box)
    {
        box.BackColor = InputSurface;
        box.ForeColor = Ink;
        box.BorderStyle = BorderStyle.FixedSingle;
    }
    static void Field(TableLayoutPanel parent,string label,TextBox box,string value)
    {
        Note(parent,label);
        Style(box);
        box.Text = value;
        AddRow(parent,new InputFrame(box));
    }
    static void Multi(TableLayoutPanel parent,string label,TextBox box,int height)
    {
        Field(parent,label,box,"");
        box.Multiline = true;
        box.ScrollBars = ScrollBars.Vertical;
        box.Height = height;
        if (box.Parent is InputFrame) ((InputFrame)box.Parent).SetMultilineHeight(height);
    }
    static void Editor(TextBox box,Control parent)
    {
        Style(box);
        box.Dock = DockStyle.Fill;
        box.Multiline = true;
        box.WordWrap = false;
        box.ScrollBars = ScrollBars.Both;
        box.Font = new Font("Consolas",10);
        parent.Controls.Add(box);
    }
    Button ButtonFor(string label,Action action,bool onlyIdle = false)
    {
        var button = new SoftButton { Text = label, AutoSize = true, MinimumSize = new Size(0,36), BackColor = Surface, ForeColor = Ink, FlatStyle = FlatStyle.Flat, Padding = new Padding(10,0,10,0) };
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = Hover;
        button.Cursor = Cursors.Hand;
        button.Click += delegate { Guard(action); };
        if (onlyIdle) idleButtons.Add(button);
        return button;
    }
    static void Row(TableLayoutPanel parent,params Control[] controls)
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0,4,0,5) };
        row.Controls.AddRange(controls);
        AddRow(parent,row);
    }
    void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) { Report(e); }
    }
    void Report(Exception e)
    {
        Log(e.Message);
        MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }
    async void RunBusy(Func<Task> action)
    {
        if (busy || Running) return;
        busy = true;
        RefreshState();
        try { await action(); }
        catch (Exception e) { Report(e); }
        finally { busy = starting = false; RefreshState(); }
    }
    bool Running { get { return server != null && !server.HasExited; } }
    void RefreshState()
    {

        bool running = Running;
        foreach (var button in idleButtons) button.Enabled = !running && !busy;
        foreach (var item in new Control[]{folder, profile, branch, memory, auto, tunnelAddress, joinPassword}) item.Enabled = !running && !busy;
        stop.Enabled = running && serverReady && !stopping;
        RefreshWorldControls();
        RefreshAdminButtons();
        start.BackColor = start.Enabled ? Accent : Surface;
        start.ForeColor = start.Enabled ? Background : Muted;
        start.FlatAppearance.BorderColor = start.Enabled ? Accent : Border;
        start.FlatAppearance.MouseOverBackColor = Blend(Accent,Ink,0.2f);
        if (softResetFailed && !starting)
            SetServerIndicator(UiLanguage.Text("Soft Reset başarısız"),Accent,Color.FromArgb(63,46,29),
                UiLanguage.Text("Ayrıntılar ve yedek konumu Konsolda."));
        else if (running && stopping)
            SetServerIndicator(UiLanguage.Text("Kapatılıyor"),Color.FromArgb(239,181,103),Color.FromArgb(63,46,29),
                shutdownSlow ? UiLanguage.Text("30 saniyeyi aştı • Konsol’u kontrol et") : UiLanguage.Text("Dünya kaydediliyor ve sunucu kapatılıyor"));
        else if (running && serverReady)
            SetServerIndicator(UiLanguage.Text("Çevrimiçi"),Ready,Color.FromArgb(24,59,53),UiLanguage.Text("Oyun bağlantı kabul etmeye hazır"));
        else if (running || starting)
            SetServerIndicator(UiLanguage.Text("Başlatılıyor"),Accent,Selection,
                passwordPrompt ?? UiLanguage.Text("Oyun hazırlanıyor • ayrıntılar Konsol’da"));
        else
            SetServerIndicator(UiLanguage.Text("Çevrimdışı"),Muted,Surface,
                busy ? UiLanguage.Text("İşlem sürüyor…") : File.Exists(Path.Combine(ServerDir,"StartServer64.bat")) ? UiLanguage.Text("Sunucu durdu") : UiLanguage.Text("Sunucu kurulumu gerekli"));
    }
    void SetServerIndicator(string text,Color foreground,Color background,string detail)
    {
        serverIndicator.Text = "●  " + text;
        serverIndicator.ForeColor = foreground;
        serverIndicator.BackColor = background;
        status.Text = detail;
    }
    void ServerOutput(string line)
    {
        if (softResetBackup != null && (line.IndexOf("soft-reset complete, server terminated",StringComparison.OrdinalIgnoreCase) >= 0 ||
            line.IndexOf("softreset-finished",StringComparison.OrdinalIgnoreCase) >= 0)) softResetComplete = true;
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(new Action(() => {
            if (!Running) return;
            if (softResetBackup != null && !softResetComplete && IsSoftResetAbort(line))
            {
                HandleSoftResetAbort(server);
                return;
            }
            if (line.IndexOf("administrator password:",StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("confirm the password:",StringComparison.OrdinalIgnoreCase) >= 0)
            {
                passwordPrompt = line.IndexOf("confirm",StringComparison.OrdinalIgnoreCase) >= 0 ?
                    UiLanguage.Text("Konsolda yönetici parolasını onayla") : UiLanguage.Text("Konsolda yeni yönetici parolasını gir");
                secret.Checked = true;
                ShowPage(console);
            }
            else if (line.EndsWith("[y/n]: ",StringComparison.Ordinal))
            {
                passwordPrompt = UiLanguage.Text("Java mod güven onayı bekleniyor. Konsol'a y veya n yaz.");
                secret.Checked = false;
                ShowPage(console);
            }
            else if (line.IndexOf("*** SERVER STARTED",StringComparison.OrdinalIgnoreCase) >= 0)
            {
                serverReady = true;
                passwordPrompt = null;
                if (softResetBackup != null)
                {
                    Log(UiLanguage.Text("Oyun normal sunucu başlangıcı bildirdi; Soft Reset tamamlanmış sayılmadı."));
                    Stop();
                }
                if (workshopUpdateTargets != null)
                {
                    Log(UiLanguage.Text("Workshop aşaması tamamlandı. Sunucu kaydedilerek kapatılıyor."));
                    Stop();
                }
            }
            else return;
            RefreshState();
        }));
    }
    void Log(string line)
    {
        if (line == null || IsDisposed) return;
        if (InvokeRequired)
        {
            if (IsHandleCreated) BeginInvoke(new Action<string>(Log),line);
            return;
        }
        if (log.TextLength > 300000) log.Text = log.Text.Substring(log.TextLength - 200000);
        log.AppendText(line + Environment.NewLine);
        log.SelectionStart = log.TextLength;
        log.ScrollToCaret();
    }
    void Browse()
    {
        using (var dialog = new FolderBrowserDialog { Description = UiLanguage.Text("Dedicated server dosyalarının konumunu seç") })
            if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
    }
    static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start("explorer.exe","\""+path+"\"");
    }
    static bool ValidProfileName(string value)
    {
        return Regex.IsMatch(value,@"\A[A-Za-z0-9_-]{1,48}\z") &&
            !Regex.IsMatch(value,@"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z",RegexOptions.IgnoreCase);
    }
    string Profile
    {
        get {
            string value = profile.Text.Trim();
            if (!ValidProfileName(value)) throw new InvalidOperationException(UiLanguage.Text("Geçerli bir sunucu profil adı gir."));
            return value;
        }
    }
    string PrefFile { get { return Path.Combine(root,"launcher.txt"); } }
    void LoadPreferences()
    {
        if (!File.Exists(PrefFile)) return;
        var p = File.ReadAllLines(PrefFile);
        if (p.Length < 4) return;
        folder.Text = p[0]; profile.Text = p[1]; branch.Text = p[2]; auto.Checked = p[3] == "True";
        if (p.Length >= 5) memory.Text = p[4];
    }
    int MemoryGB()
    {
        int value;
        if (!int.TryParse(memory.Text,out value) || value < 2 || value > 512)
            throw new InvalidOperationException(UiLanguage.Text("Java belleği için 2–512 arasında bir GB değeri gir."));
        return value;
    }
    void SavePreferences()
    {
        var name = string.IsNullOrWhiteSpace(profile.Text) ? "" : Profile;
        if (!Path.IsPathRooted(ServerDir) || ServerDir.IndexOfAny(new[]{'\r','\n','"'}) >= 0)
            throw new InvalidOperationException(UiLanguage.Text("Sunucu klasörü için tam bir Windows yolu seç."));
        if (!Regex.IsMatch(branch.Text.Trim(),@"\A[A-Za-z0-9_.-]*\z"))
            throw new InvalidOperationException(UiLanguage.Text("Steam dalının teknik adını gir."));
        Directory.CreateDirectory(root);
        File.WriteAllLines(PrefFile,new[]{ServerDir,name,branch.Text.Trim(),auto.Checked.ToString(),MemoryGB().ToString()},Utf8);
    }
    readonly Dictionary<Process,Task> promptReaders = new Dictionary<Process,Task>();
    Process Launch(string exe,string args,string dir,Action<string> capture = null,Encoding encoding = null,bool promptOutput = false)
    {
        var process = new Process();
        process.StartInfo = new ProcessStartInfo(exe,args) {
            WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = encoding, StandardErrorEncoding = encoding
        };
        DataReceivedEventHandler receive = (sender,e) => {
            if (e.Data == null) return;
            if (capture != null) capture(e.Data);
            Log(e.Data);
        };
        process.OutputDataReceived += receive;
        process.ErrorDataReceived += receive;
        process.Start();
        if(promptOutput) promptReaders[process]=Task.Run(()=>ConsolePromptReader.Read(process.StandardOutput,line=> {
            if(capture!=null) capture(line);
            Log(line);
        }));
        else process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }
    async Task Install()
    {
        SavePreferences();
        string target = ServerDir.TrimEnd(Path.DirectorySeparatorChar);
        if (target.EndsWith(":") || target.Length < 4) throw new InvalidOperationException(UiLanguage.Text("Bir alt klasör seç."));
        string steam = Steam, exe = Path.Combine(steam,"steamcmd.exe"), beta = branch.Text.Trim();
        ShowPage(console);
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(steam);
        if (!File.Exists(exe))
        {
            Log(UiLanguage.Text("SteamCMD indiriliyor…"));
            await Task.Run(() => {
                string zip = Path.Combine(steam,"steamcmd.zip");
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var client = new WebClient()) client.DownloadFile("https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip",zip);
                using (var archive = ZipFile.OpenRead(zip))
                    archive.GetEntry("steamcmd.exe").ExtractToFile(exe,true);
                File.Delete(zip);
            });
        }
        string script = Path.Combine(steam,"knox-install.txt");
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            var commands = new List<string> {
                "@ShutdownOnFailedCommand 1","@NoPromptForPassword 1","@sSteamCmdForcePlatformType windows",
                "force_install_dir \""+target+"\"","login anonymous"
            };
            if (attempt > 1) commands.Add("app_info_update 1");
            commands.Add("app_update 380870"+(beta.Length == 0 ? "" : " -beta "+beta)+" validate");
            commands.Add("quit");
            File.WriteAllLines(script,commands,Utf8);

            var messages = new System.Collections.Concurrent.ConcurrentQueue<string>();
            int exitCode;
            using (var process = Launch(exe,"+runscript knox-install.txt",steam,line => {
                if (line.IndexOf("380870",StringComparison.Ordinal) >= 0) messages.Enqueue(line);
            },Utf8))
            {
                process.StandardInput.Close();
                await Task.Run(() => process.WaitForExit());
                exitCode = process.ExitCode;
            }
            if (exitCode == 0 && messages.Any(InstallConfirmed) &&
                File.Exists(Path.Combine(target,"StartServer64.bat")))
            {
                Log(UiLanguage.Text("Sunucu dosyaları hazır. Sunucu sekmesinden Başlat'a bas."));
                return;
            }
            string error = messages.LastOrDefault(line => line.StartsWith("ERROR!",StringComparison.OrdinalIgnoreCase));
            if (attempt == 3 || error == null || error.IndexOf("Missing configuration",StringComparison.OrdinalIgnoreCase) < 0)
                throw new InvalidOperationException(UiLanguage.Text("SteamCMD kurulumu tamamlamadı (çıkış kodu ") + exitCode + "). "
                    + (error ?? UiLanguage.Text("Konsol çıktısını kontrol et.")));
            Log(UiLanguage.Text("SteamCMD uygulama yapılandırmasını alamadı. Uygulama bilgisi yenilenerek tekrar denenecek (") + (attempt + 1) + "/3).");
            await Task.Delay(3000);
        }
    }
    static bool InstallConfirmed(string line)
    {
        return Regex.IsMatch(line, @"^\s*Success! App '380870' (?:fully installed|already up to date)\b", RegexOptions.IgnoreCase);
    }

    Task StartServer() { return StartServerWithNetwork(auto.Checked && workshopUpdateTargets == null,null); }
    async Task StartServerWithNetwork(bool mapPorts,int[] overridePorts,bool softReset = false)
    {
        SavePreferences();
        softResetFailed = false;
        starting = true;
        RefreshState();
        string name = Profile;
        string vendor = Path.Combine(ServerDir,"StartServer64.bat");
        if (!File.Exists(vendor)) throw new InvalidOperationException(UiLanguage.Text("Önce sunucuyu kur."));
        if (mapPorts)
        {
            try { await Map(false); }
            catch (Exception e) { network.Text = e.Message; Log(e.Message); }
        }
        string script = Path.Combine(ServerDir,"KnoxStart.generated.bat");
        IEnumerable<string> lines = await PrepareZombieBuddy(PrepareBatch(File.ReadAllLines(vendor,Encoding.Default),MemoryGB(),overridePorts != null).ToArray());
        if (softReset)
        {
            string[] originalLines = lines.ToArray();
            var resetLines = originalLines.Select(line => line.IndexOf("zombie.network.GameServer",StringComparison.OrdinalIgnoreCase) >= 0 &&
                !line.TrimStart().StartsWith("rem ",StringComparison.OrdinalIgnoreCase) ? AddSoftResetArgument(line) : line).ToArray();
            if (resetLines.SequenceEqual(originalLines)) throw new InvalidOperationException(UiLanguage.Text("Bu başlangıç betiğine Soft Reset parametresi eklenemedi."));
            lines = resetLines;
            script = Path.Combine(ServerDir,"KnoxSoftReset.generated.bat");
        }
        File.WriteAllLines(script,lines,Encoding.Default);
        ShowPage(console);
        Log(UiLanguage.Text("Sunucu başlatılıyor. İlk açılışta yönetici parolası istenebilir."));
        stopping = serverReady = shutdownSlow = false;
        passwordPrompt = null;
        string options = overridePorts == null ? "" : " -port "+overridePorts[0]+" -udpport "+overridePorts[1];
        server = Launch(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
            "/d /c " + Path.GetFileName(script) + " -servername " + name + options,ServerDir,ServerOutput,null,true);
        sessionPorts = overridePorts;
        WatchServer(server);
    }
    static IEnumerable<string> PrepareBatch(IEnumerable<string> lines,int memoryGB,bool forwardAll = false)
    {
        foreach (string original in lines)
        {
            if (Regex.IsMatch(original,@"^\s*@?pause\s*(?:>\s*nul)?\s*$",RegexOptions.IgnoreCase)) continue;
            string line = Regex.Replace(original,@"(?<!\S)-Xms\d+[kKmMgG](?!\S)","-Xms2g");
            line = Regex.Replace(line,@"(?<!\S)-Xmx\d+[kKmMgG](?!\S)","-Xmx"+memoryGB+"g");
            if (line.IndexOf("zombie.network.GameServer",StringComparison.OrdinalIgnoreCase) >= 0 && !line.Contains("%*"))
            {
                if (forwardAll) line = Regex.Replace(line,@"(?:\s+%~?[1-9]\b)+\s*$","");
                if (!Regex.IsMatch(line,@"%~?1\b")) line += " %*";
            }
            yield return line;
        }
    }
    async void WatchServer(Process process)
    {
        await Task.Run(() => process.WaitForExit());
        Task reader;
        if(promptReaders.TryGetValue(process,out reader)) { await reader; promptReaders.Remove(process); }
        Log(UiLanguage.Text("Sunucu işlemi sona erdi. Çıkış kodu ") + process.ExitCode);
        if (server == process)
        {
            server = null;
            sessionPorts = null;
            stopping = false;
            FinishWorkshopUpdate();
            FinishSoftReset();
            if (!joinPassword.Modified) LoadJoinPassword();
        }
        process.Dispose();
        RefreshState();
    }
    async void Stop()
    {
        if (!Running || !serverReady || stopping) return;
        Process process = server;
        try { process.StandardInput.WriteLine("quit"); }
        catch (IOException e) { Report(e); return; }
        stopping = true;
        ShowPage(console);
        RefreshState();
        Log(UiLanguage.Text("Kaydetme ve kapanış komutu gönderildi."));
        await Task.Delay(TimeSpan.FromSeconds(30));
        if (server != process || !Running) return;
        shutdownSlow = true;
        RefreshState();
        Log(UiLanguage.Text("Sunucu 30 saniye sonra hâlâ çalışıyor. Kapanış durumunu yukarıdaki oyun çıktısından kontrol et."));
    }
    void SendCommand()
    {
        if (!Running) return;
        if (string.Equals(command.Text.Trim(),"quit",StringComparison.OrdinalIgnoreCase))
        {
            if (!serverReady)
                throw new InvalidOperationException(UiLanguage.Text("Sunucu hazır olana kadar quit gönderilemez. Parola istemini kontrol et."));
            Stop();
        }
        else server.StandardInput.WriteLine(command.Text);
        command.Clear();
    }
    string IniPath { get { return Path.Combine(data,"Server",Profile+".ini"); } }
    static Dictionary<string,string> Parse(string contents)
    {
        var values = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in Regex.Split(contents,"\r?\n"))
        {
            var match = Regex.Match(line,@"^\s*([A-Za-z0-9_.-]+)\s*=(.*)$");
            if (match.Success) values[match.Groups[1].Value] = match.Groups[2].Value.Trim();
        }
        return values;
    }
    static string Merge(string contents, IDictionary<string,string> changes)
    {
        string newline = contents.Contains("\r\n") ? "\r\n" : "\n";
        if (changes.Values.Any(value => value.IndexOfAny(new[]{'\n','\r'}) >= 0))
            throw new InvalidOperationException(UiLanguage.Text("Ayar değeri tek satır olmalı."));
        var pending = new Dictionary<string,string>(changes,StringComparer.OrdinalIgnoreCase);
        string updated = Regex.Replace(contents,@"(?m)^(\s*?)([A-Za-z0-9_.-]+)([ \t]*=)[^\r\n]*",match => {
            string key = match.Groups[2].Value, value;
            if (!changes.TryGetValue(key,out value)) return match.Value;
            pending.Remove(key);
            
            return match.Groups[1].Value + key + match.Groups[3].Value + value;
        });
        if (pending.Count > 0 && updated.Length > 0 && !updated.EndsWith("\n")) updated += newline;
        foreach (var item in pending) updated += item.Key+"="+item.Value+newline;
        return updated;
    }
    static string Value(Dictionary<string,string> entries,string key,string fallback = "")
    {
        string result;
        return entries.TryGetValue(key,out result) ? result : fallback;
    }
    static bool ModKey(string key)
    {
        return new[]{"Mods","WorkshopItems","Map"}.Contains(key,StringComparer.OrdinalIgnoreCase);
    }
    void LoadJoinPassword()
    {
        joinPasswordPath = null;
        lastJoinPassword = "";
        try
        {
            string target = IniPath;
            if (File.Exists(target))
            {
                lastJoinPassword = Value(Parse(File.ReadAllText(target)),"Password");
                joinPasswordPath = target;
            }
        }
        catch (IOException) {}
        catch (InvalidOperationException) {}
        joinPassword.Text = lastJoinPassword;
        joinPassword.Modified = false;
        passwordStatus.Text = joinPasswordPath == null ? UiLanguage.Text("Profil ilk açılışta oluşur.") :
            lastJoinPassword.Length == 0 ? UiLanguage.Text("Şifre yok") : UiLanguage.Text("Şifre etkin");
    }

    static string WithJoinPassword(string ini,string password)
    {
        if (password.Any(char.IsControl) || password.Trim() != password)
            throw new InvalidOperationException(UiLanguage.Text("Şifrenin başında veya sonunda boşluk ya da kontrol karakteri kullanma."));
        return Merge(ini,new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"Password",password}});
    }

    void SaveJoinPassword()
    {
        if (Running || busy) return;
        string target = IniPath;
        if (target != joinPasswordPath || !File.Exists(target))
        {
            LoadJoinPassword();
            throw new InvalidOperationException(UiLanguage.Text("Profil dosyasını yüklemek için sunucuyu bir kez başlatıp durdur veya Sunucu sayfasını yeniden aç."));
        }
        string current = File.ReadAllText(target);
        if (Value(Parse(current),"Password") != lastJoinPassword)
        {
            LoadJoinPassword();
            throw new InvalidOperationException(UiLanguage.Text("Şifre dışarıdan değişti. Güncel değer yüklendi."));
        }
        string updated = WithJoinPassword(current,joinPassword.Text);
        if (updated != current) WriteBackup(target,updated);
        if (loaded && configFile == target && originalIni == current)
        {
            foreach (DataGridViewRow row in settings.Rows)
                if (string.Equals(Convert.ToString(row.Cells[0].Value),"Password",StringComparison.OrdinalIgnoreCase) &&
                    Convert.ToString(row.Cells[1].Value) == lastJoinPassword) row.Cells[1].Value = joinPassword.Text;
            if (Value(Parse(raw.Text),"Password") == lastJoinPassword) raw.Text = WithJoinPassword(raw.Text,joinPassword.Text);
            originalIni = updated;
        }
        lastJoinPassword = joinPassword.Text;
        joinPassword.Modified = false;
        passwordStatus.Text = lastJoinPassword.Length == 0 ? UiLanguage.Text("Şifre kaldırıldı.") : UiLanguage.Text("Şifre kaydedildi.");
    }

    string ReadIni()
    {
        if (!File.Exists(IniPath)) throw new InvalidOperationException(UiLanguage.Text("Bu profil henüz oluşmadı. Sunucuyu bir kez başlat ve kapat."));
        return File.ReadAllText(IniPath);
    }
    void ClearProfileConfig()
    {
        loaded = false;
        configFile = originalIni = null;
        modProfileStatus.Text = "";
        activeModProfile = null;
        settings.Rows.Clear();
        raw.Clear();
        raw.Modified = false;
        workshop.Clear();
        mods.Clear();
        maps.Clear();
    }

    void LoadSavedProfileIfAvailable()
    {
        if (!ValidProfileName(profile.Text.Trim()) || !File.Exists(IniPath)) return;
        LoadConfig();
    }

    void LoadConfig()
    {
        string saved = ReadIni();
        configFile = IniPath;
        originalIni = saved;
        raw.Text = originalIni;
        raw.Modified = false;
        var values = Parse(originalIni);
        settings.Rows.Clear();
        var descriptions = IniDescriptions(originalIni);
        foreach (var item in values.Where(item => !ModKey(item.Key))) AddSettingRow(item.Key,item.Value,Value(descriptions,item.Key));
        workshop.Text = Value(values,"WorkshopItems").Replace(";",Environment.NewLine);
        mods.Text = Value(values,"Mods").Replace(";",Environment.NewLine);
        maps.Text = Value(values,"Map").Replace(";",Environment.NewLine);
        loaded = true;
        RenderWorkshopList();
    }
    bool ConfirmReloadSettings()
    {
        return MessageBox.Show(this,UiLanguage.Text("Profil dosyası dışarıdan değişti. Kayıtlı ayarlar yeniden yüklensin mi? Yeniden yüklenen sunucu ve mod alanlarındaki kaydedilmemiş değişiklikler silinir. Hayır dersen düzenlemelerin korunur."),
            Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }
    bool VerifyLoaded()
    {
        if (!loaded || IniPath != configFile) throw new InvalidOperationException(UiLanguage.Text("Önce bu profilin dosyalarını diskten yükle."));
        if (ReadIni() != originalIni)
        {
            if (ConfirmReloadSettings()) LoadConfig();
            return false;
        }
        return true;
    }
    static void WriteBackup(string file,string content)
    {
        string temp = file + ".knox-tmp";
        File.WriteAllText(temp,content,Utf8);
        if (File.Exists(file)) File.Replace(temp,file,file+".knox-backup");
        else File.Move(temp,file);
    }
    void SaveConfig()
    {
        if (!VerifyLoaded()) return;
        settings.EndEdit();
        string ini;
        if ((bool)raw.Tag)
        {
            var old = Parse(originalIni);
            var current = Parse(raw.Text);
            foreach (string key in new[]{"Mods","WorkshopItems","Map"})
                if (Value(old,key) != Value(current,key))
                    throw new InvalidOperationException(UiLanguage.Text("WorkshopItems, Mods ve Map değerlerini Modlar sekmesinden değiştir."));
            ini = raw.Text;
        }
        else
        {
            var old = Parse(originalIni);
            var changes = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow row in settings.Rows)
            {
                string key = Convert.ToString(row.Cells[0].Value), value = Convert.ToString(row.Cells[1].Value);
                if (Value(old,key) != value) changes[key] = value;
            }
            ini = Merge(originalIni,changes);
        }
        Ports(ini);
        if (ini != originalIni) WriteBackup(configFile,ini);

        LoadConfig();
        RefreshConnectionDetails();
        LoadJoinPassword();
        MessageBox.Show(this,UiLanguage.Text("Profil ayarları kaydedildi."),Text);
    }
    sealed class WorkshopItem
    {
        public string Id, Title;
        public long Updated;
        public string PreviewUrl;
        public string[] ModIds;
        public override string ToString() { return Title + "   [" + Id + "]"; }
    }
    static string[] WorkshopIds(string input)
    {
        var ids = new List<string>();
        foreach (string token in Regex.Split(input,@"[,;\r\n]+").Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            string id = token;
            Uri url;
            if (Uri.TryCreate(token,UriKind.Absolute,out url) &&
                (url.Scheme == "https" || url.Scheme == "http") &&
                url.Host.Equals("steamcommunity.com",StringComparison.OrdinalIgnoreCase) &&
                new[]{"/sharedfiles/filedetails","/workshop/filedetails"}.Contains(url.AbsolutePath.TrimEnd('/'),StringComparer.OrdinalIgnoreCase))
                id = Regex.Match(url.Query,@"[?&]id=([0-9]+)(?:&|$)").Groups[1].Value;
            ulong number;
            if (!Regex.IsMatch(id,@"\A[0-9]+\z") || !ulong.TryParse(id,out number) || number == 0)
                throw new InvalidOperationException(UiLanguage.Text("Geçersiz Workshop kimliği veya bağlantısı: ") + token);
            id = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!ids.Contains(id)) ids.Add(id);
        }
        return ids.ToArray();
    }
    static string[] PublishedModIds(string description)
    {
        string plain = WebUtility.HtmlDecode(Regex.Replace(description,@"\[/?(?:b|i|u|h[1-3])\]","",RegexOptions.IgnoreCase));
        return Regex.Matches(plain,@"(?im)^\s*Mod\s+ID\s*:\s*([^;\r\n]+)")
            .Cast<Match>().Select(match => match.Groups[1].Value.Trim())
            .Where(value => value.Length > 0 && value.Length <= 150 && value.IndexOf('[') < 0)
            .Distinct(StringComparer.Ordinal).ToArray();
    }
    static WorkshopItem[] ParseWorkshopResponse(string json,string[] requested)
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
        var envelope = serializer.DeserializeObject(json) as Dictionary<string,object>;
        object response, rows;
        if (envelope == null || !envelope.TryGetValue("response",out response) ||
            !(response is Dictionary<string,object>) ||
            !((Dictionary<string,object>)response).TryGetValue("publishedfiledetails",out rows) ||
            !(rows is object[])) throw new InvalidOperationException(UiLanguage.Text("Steam Workshop yanıtı okunamadı."));
        var found = new Dictionary<string,WorkshopItem>();
        foreach (var row in ((object[])rows).OfType<Dictionary<string,object>>())
        {
            object id, app, result, title, description, fileType;
            if (!row.TryGetValue("publishedfileid",out id) || !row.TryGetValue("result",out result) || Convert.ToString(result) != "1" ||
                !row.TryGetValue("consumer_app_id",out app) || Convert.ToString(app) != "108600" ||
                (row.TryGetValue("file_type",out fileType) && Convert.ToString(fileType) == "2") ||
                !row.TryGetValue("title",out title) || string.IsNullOrWhiteSpace(Convert.ToString(title))) continue;
            row.TryGetValue("description",out description);
            string key = Convert.ToString(id);
            object timestamp;
            long updated;
            row.TryGetValue("time_updated",out timestamp);
            long.TryParse(Convert.ToString(timestamp),out updated);
            object previewUrl;
            row.TryGetValue("preview_url",out previewUrl);
            found[key] = new WorkshopItem { Id = key, Updated = updated, Title = Convert.ToString(title), ModIds = PublishedModIds(Convert.ToString(description)), PreviewUrl = Convert.ToString(previewUrl) };
        }
        return requested.Where(found.ContainsKey).Select(id => found[id]).ToArray();
    }
    sealed class WorkshopClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            var request = base.GetWebRequest(address);
            request.Timeout = 15000;
            var http = request as HttpWebRequest;
            if (http != null) http.ReadWriteTimeout = 15000;
            return request;
        }
    }
    static async Task<WorkshopItem[]> LookupWorkshop(string[] ids)
    {
        return await Task.Run(() => {
            var results = new List<WorkshopItem>();
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var client = new WorkshopClient())
            {
                for (int offset = 0; offset < ids.Length; offset += 50)
                {
                    string[] batch = ids.Skip(offset).Take(50).ToArray();
                    var form = new System.Collections.Specialized.NameValueCollection();
                    form["itemcount"] = batch.Length.ToString();
                    for (int i = 0; i < batch.Length; i++) form["publishedfileids[" + i + "]"] = batch[i];
                    byte[] payload = client.UploadValues("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/","POST",form);
                    results.AddRange(ParseWorkshopResponse(Utf8.GetString(payload),batch));
                }
            }
            return results.ToArray();
        });
    }
    void RefreshModTotals()
    {
        int items = workshop.Text.Split(new[]{';','\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Select(id => id.Trim()).Where(id => id.Length > 0).Distinct(StringComparer.Ordinal).Count();
        string active = JoinItems(mods.Text,false);
        int enabled = active.Length == 0 ? 0 : active.Split(';').Length;
        modTotals.Text = UiLanguage.Text("Workshop öğesi: ") + items + UiLanguage.Text("   •   Benzersiz etkin mod kimliği: ") + enabled;
    }
    void RenderWorkshopList()
    {
        RefreshModTotals();
        string previous = SelectedWorkshopId();
        var items = workshop.Text.Split(new[]{';','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        string query = workshopFilter.Text.Trim();
        workshopList.BeginUpdate();
        workshopList.Items.Clear();
        foreach (string rawId in items)
        {
            string id = rawId.Trim();
            if (query.Length > 0 && id.IndexOf(query,StringComparison.OrdinalIgnoreCase) < 0 &&
                PreviewTitle(id,PreviewFor(id)).IndexOf(query,StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            workshopList.Items.Add(id);
            if (id == previous) workshopList.SelectedIndex = workshopList.Items.Count - 1;
        }
        workshopList.EndUpdate();
        workshopStatus.Text = query.Length > 0
            ? workshopList.Items.Count + " / " + items.Length + UiLanguage.Text(" Workshop öğesi")
            : items.Length == 0 ? UiLanguage.Text("Profilde Workshop öğesi yok.") : items.Length + UiLanguage.Text(" Workshop öğesi");
        CompleteWorkshopArtwork();
    }
    string SelectedWorkshopId()
    {
        return workshopList.SelectedItem as string;
    }
    void OpenWorkshop()
    {
        string selected = SelectedWorkshopId();
        if (selected != null)
            Process.Start("https://steamcommunity.com/sharedfiles/filedetails/?id=" + WorkshopIds(selected).Single());
    }
    void RemoveWorkshop()
    {
        if (!VerifyLoaded()) return;
        string selected = SelectedWorkshopId();
        if (selected == null) return;
        workshop.Text = string.Join(Environment.NewLine,WorkshopIds(workshop.Text).Where(id => id != selected));
        workshopStatus.Text = UiLanguage.Text("Workshop öğesi kaldırıldı. İlgili etkin mod kimliklerini aşağıdaki listeden düzenle ve kaydet.");
    }
    async Task RefreshWorkshopNames()
    {
        if (!VerifyLoaded()) return;
        string[] ids = WorkshopIds(workshop.Text);
        if (ids.Length == 0) return;
        workshopStatus.Text = UiLanguage.Text("Steam Workshop sorgulanıyor…");
        try
        {
            var found = await LookupWorkshop(ids);
            foreach (var item in found) workshopCache[item.Id] = item;
            RenderWorkshopList();
            if (found.Length != ids.Length) workshopStatus.Text += " • " + (ids.Length - found.Length) + UiLanguage.Text(" öğenin adı alınamadı.");
        }
        catch { RenderWorkshopList(); throw; }
    }
    static bool IsWorkshopLookup(string query)
    {
        return query.IndexOf("://",StringComparison.Ordinal) >= 0 || Regex.IsMatch(query,@"\A[0-9,;\s]+\z");
    }

    static string[] BrowseResultIds(string html)
    {
        string decoded = WebUtility.HtmlDecode(html).Replace(@"\u002F","/").Replace(@"\u003F","?")
            .Replace(@"\u003D","=").Replace(@"\/","/");
        return Regex.Matches(decoded,@"(?:sharedfiles|workshop)/filedetails/?\?id=([0-9]{1,20})(?![0-9])",RegexOptions.IgnoreCase)
            .Cast<Match>().Select(match => match.Groups[1].Value).Distinct().Take(40).ToArray();
    }

    string[] LocalModIdMatches(string query)
    {
        var matches = workshopCache.Values.Where(item => item.ModIds.Contains(query,StringComparer.OrdinalIgnoreCase))
            .Select(item => item.Id).ToList();
        if (!Directory.Exists(WorkshopContent)) return matches.ToArray();
        foreach (string package in Directory.EnumerateDirectories(WorkshopContent))
        {
            string id = Path.GetFileName(package);
            if (!Regex.IsMatch(id,@"\A[0-9]{1,20}\z")) continue;
            string directory = Path.Combine(package,"mods");
            if (!Directory.Exists(directory)) continue;
            try
            {
                bool found = Directory.EnumerateDirectories(directory)
                    .SelectMany(mod => new[]{mod}.Concat(Directory.EnumerateDirectories(mod)))
                    .Select(mod => Path.Combine(mod,"mod.info")).Where(File.Exists)
                    .Any(info => Value(Parse(File.ReadAllText(info)),"id").TrimStart('\\').Equals(query,StringComparison.OrdinalIgnoreCase));
                if (found) matches.Add(id);
            }
            catch (IOException) {}
            catch (UnauthorizedAccessException) {}
        }
        return matches.Distinct().ToArray();
    }

    async Task FindWorkshop()
    {
        if (!loaded) LoadConfig();
        if (!VerifyLoaded()) return;
        var ids = WorkshopIds(workshopQuery.Text);
        if (ids.Length == 0) throw new InvalidOperationException(UiLanguage.Text("Workshop kimliği veya bağlantısı gir."));
        workshopStatus.Text = UiLanguage.Text("Steam Workshop sorgulanıyor…");
        try
        {
            var found = await LookupWorkshop(ids);
            foreach (var item in found) workshopCache[item.Id] = item;
            RenderWorkshopList();
            if (found.Length == 0) throw new InvalidOperationException(UiLanguage.Text("Bu kimliklerle erişilebilir bir Project Zomboid Workshop modu bulunamadı."));
            var missing = ids.Except(found.Select(item => item.Id)).ToArray();
            ShowWorkshopResults(found,missing,true);
        }
        catch { RenderWorkshopList(); throw; }
    }
    void ShowWorkshopResults(WorkshopItem[] found,string[] missing,bool selectAll)
    {
        using (var dialog = new Form { Text = UiLanguage.Text("Steam Workshop sonuçları"), Size = new Size(720,500), MinimumSize = new Size(580,400),
            StartPosition = FormStartPosition.CenterParent, BackColor = Background, ForeColor = Ink, Font = Font, ShowInTaskbar = false })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12) };
            dialog.Controls.Add(layout);
            Note(layout,UiLanguage.Text("Tüm bulunan modüller seçili. İstemediğin modüllerin işaretini sağdaki Düzenle düğmesinden kaldırabilirsin."));
            if (missing.Length > 0) Note(layout,UiLanguage.Text("Bulunamadı: ") + string.Join(", ",missing));
            var grid = new DataGridView { Dock = DockStyle.Fill, BackgroundColor = Surface,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
            ThemeGrid(grid);
            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = UiLanguage.Text("Ekle"), FillWeight = 14 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = UiLanguage.Text("Workshop öğesi"), ReadOnly = true, FillWeight = 90 });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = UiLanguage.Text("Etkin mod kimlikleri"), FillWeight = 55 });
            int index = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.Controls.Add(grid,0,index);
            var selections = new Dictionary<string,string[]>();
            foreach (var item in found)
            {
                selections[item.Id] = item.ModIds;
                int row = grid.Rows.Add(selectAll,item.ToString(),ModSelectionLabel(item,selections[item.Id]));
                grid.Rows[row].Tag = item;
            }
            grid.CellContentClick += (sender,e) => {
                if (e.RowIndex < 0 || e.ColumnIndex != 2) return;
                var row = grid.Rows[e.RowIndex];
                var item = (WorkshopItem)row.Tag;
                if (item.ModIds.Length == 0) return;
                selections[item.Id] = ChooseModIds(dialog,item,selections[item.Id]);
                row.Cells[2].Value = ModSelectionLabel(item,selections[item.Id]);
            };
            var add = new Button { Text = UiLanguage.Text("Seçilenleri listeye ekle"), AutoSize = true, BackColor = Surface, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = UiLanguage.Text("Vazgeç"), AutoSize = true, BackColor = Surface, DialogResult = DialogResult.Cancel };
            Row(layout,add,cancel);
            dialog.AcceptButton = add;
            dialog.CancelButton = cancel;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            grid.EndEdit();
            var chosen = grid.Rows.Cast<DataGridViewRow>().Where(row => Convert.ToBoolean(row.Cells[0].Value))
                .Select(row => (WorkshopItem)row.Tag).ToArray();
            workshop.Text = string.Join(Environment.NewLine,WorkshopIds(workshop.Text).Concat(chosen.Select(item => item.Id)).Distinct());
            mods.Text = JoinItems(mods.Text + ";" + string.Join(";",chosen.SelectMany(item => selections[item.Id])),false).Replace(";",Environment.NewLine);
            workshopStatus.Text = chosen.Length == 0 ? UiLanguage.Text("Öğe seçilmedi.") : UiLanguage.Text("Seçilen öğeler listeye eklendi. Uygulamak için Modları kaydet’e bas.");
        }
    }
    static string ModSelectionLabel(WorkshopItem item,string[] selected)
    {
        if (item.ModIds.Length == 0) return UiLanguage.Text("Açıklamada kimlik yok");
        if (selected.Length == 1 && item.ModIds.Length == 1) return selected[0];
        return selected.Length + " / " + item.ModIds.Length + UiLanguage.Text(" seçili • Düzenle");
    }
    string[] ChooseModIds(Form owner,WorkshopItem item,string[] selected)
    {
        using (var dialog = new Form { Text = item.Title, Size = new Size(540,360), StartPosition = FormStartPosition.CenterParent,
            BackColor = Background, ForeColor = Ink, Font = Font, ShowInTaskbar = false })
        {
            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BackColor = Surface, ForeColor = Ink };
            foreach (string id in item.ModIds) list.Items.Add(id,selected.Contains(id));
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(6) };
            var apply = new Button { Text = UiLanguage.Text("Seçimi uygula"), AutoSize = true, BackColor = Surface, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = UiLanguage.Text("Vazgeç"), AutoSize = true, BackColor = Surface, DialogResult = DialogResult.Cancel };
            bar.Controls.AddRange(new Control[]{apply,cancel});
            dialog.Controls.Add(list);
            dialog.Controls.Add(bar);
            dialog.AcceptButton = apply;
            dialog.CancelButton = cancel;
            return dialog.ShowDialog(owner) == DialogResult.OK ? list.CheckedItems.Cast<string>().ToArray() : selected;
        }
    }
    static string JoinItems(string input,bool parseWorkshop)
    {
        if (parseWorkshop) return string.Join(";",WorkshopIds(input));
        var list = new List<string>();
        foreach (string item in Regex.Split(input,@"[;\r\n]+").Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            if (!list.Contains(item)) list.Add(item);
        }
        return string.Join(";",list);
    }
    async Task SortMods()
    {
        if (!VerifyLoaded()) return;
        string input = mods.Text;
        string[] ids = JoinItems(input,false).Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries);
        if (ids.Length == 0) throw new InvalidOperationException(UiLanguage.Text("Önce etkin mod listesine mod ekle."));
        string[] items = WorkshopIds(workshop.Text);
        string serverDir = ServerDir;
        bool legacy = string.Equals(branch.Text.Trim(),"legacy41",StringComparison.OrdinalIgnoreCase);
        var notices = new List<string>();
        string[] sorted = await Task.Run(() => {
            var libraries = new[]{serverDir,Steam}.Concat(ModOrder.SteamLibraries());
            var roots = new[]{Path.Combine(data,"mods")}.Concat(libraries.SelectMany(library =>
                items.Select(id => Path.Combine(library,"steamapps","workshop","content","108600",id,"mods"))));
            var rules = ModOrder.ReadMetadata(roots,ModOrder.GameVersion(Path.Combine(data,"server-console.txt"),legacy));
            string overrides = Path.Combine(data,"Lua","sorting_rules.txt");
            if (File.Exists(overrides)) ModOrder.AddOverrides(rules,File.ReadAllText(overrides));
            return ModOrder.Sort(ids,rules,notices);
        });
        if (!VerifyLoaded()) return;
        if (mods.Text != input) throw new InvalidOperationException(UiLanguage.Text("Sıralama sırasında mod listesi değişti. Düğmeye tekrar bas."));
        mods.Text = string.Join(Environment.NewLine,sorted);
        string result = ids.SequenceEqual(sorted) ? UiLanguage.Text("Okunabilen kurallara göre sıra değişmedi.") :
            UiLanguage.Text("Yükleme sırası düzenlendi. Uygulamak için Modları kaydet’e bas.");
        workshopStatus.Text = result;
        if (notices.Count > 0)
        {
            foreach (string notice in notices) Log(notice);
            workshopStatus.Text += "  •  " + notices.Count + UiLanguage.Text(" uyarı (Konsol)");
            MessageBox.Show(this,result + Environment.NewLine + Environment.NewLine +
                string.Join(Environment.NewLine,notices.Take(10)) +
                (notices.Count > 10 ? Environment.NewLine + UiLanguage.Text("Tüm uyarılar Konsol sekmesinde.") : ""),
                UiLanguage.Text("Mod yükleme sırası"),MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }
    void SaveMods()
    {
        if (!loaded || IniPath != configFile) throw new InvalidOperationException(UiLanguage.Text("Önce bu profilin dosyalarını diskten yükle."));
        var changes = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"WorkshopItems",JoinItems(workshop.Text,true)}, {"Mods",JoinItems(mods.Text,false)}, {"Map",JoinItems(maps.Text,false)}
        };
        if (changes["Map"].Length == 0) throw new InvalidOperationException(UiLanguage.Text("En az bir harita adı gir."));
        string disk = ReadIni();
        string updated = MergeModEdits(originalIni,disk,changes);
        if (updated != disk) WriteBackup(configFile,updated);
        LoadConfig();
        MessageBox.Show(this,UiLanguage.Text("Mod ve harita sırası kaydedildi."),Text);
    }
    static int[] Ports(string source)
    {
        var entries = Parse(source);
        int game, direct;
        if (!int.TryParse(Value(entries,"DefaultPort","16261"),out game) || game < 1 || game > 65535 ||
            !int.TryParse(Value(entries,"UDPPort","16262"),out direct) || direct < 1 || direct > 65535 || game == direct)
            throw new InvalidOperationException(UiLanguage.Text("DefaultPort ve UDPPort için birbirinden farklı 1–65535 arası değerler gir."));
        return new[]{game,direct};
    }
    static void ConnectionRow(TableLayoutPanel parent,Label label,params Button[] actions)
    {
        label.AutoSize = true;
        label.Dock = DockStyle.Top;
        label.Margin = new Padding(4,8,4,3);
        label.Font = new Font("Segoe UI Semibold",10);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.ForeColor = Ink;
        AddRow(parent,label);
        Row(parent,actions.Cast<Control>().ToArray());
    }

    static string AddressWithPort(string ip,int[] ports)
    {
        return string.IsNullOrEmpty(ip) || ports == null ? "" : ip + ":" + ports[0];
    }

    void RefreshConnectionDetails()
    {
        try { connectionPorts = sessionPorts ?? CurrentPorts(); }
        catch (Exception) { connectionPorts = null; }
        try { lanIp = LocalAddress(); }
        catch (Exception) { lanIp = null; }
        UpdateConnectionDetails();
    }

    void UpdateConnectionDetails()
    {
        string local = AddressWithPort(lanIp,connectionPorts);
        string external = AddressWithPort(internetIp,connectionPorts);
        lanDetails.Text = UiLanguage.Text("Yerel ağ   ") + (local.Length == 0 ? lanIp ?? UiLanguage.Text("IP bulunamadı") : local);
        internetDetails.Text = UiLanguage.Text("İnternet   ") + (external.Length == 0 ? internetIp ?? UiLanguage.Text("Dış IP sorgulanmadı") : external);
        portDetails.Text = connectionPorts == null ? UiLanguage.Text("Profil portları okunamadı") :
            "UDP  " + connectionPorts[0] + " / " + connectionPorts[1];
        copyLan.Enabled = local.Length > 0;
        copyLanIp.Enabled = !string.IsNullOrEmpty(lanIp);
        copyInternet.Enabled = external.Length > 0;
        copyInternetIp.Enabled = !string.IsNullOrEmpty(internetIp);
        copyPort.Enabled = copyDirectPort.Enabled = connectionPorts != null;
    }

    async void ReadInternetIp()
    {
        discoverInternet.Enabled = false;
        try
        {
            internetIp = await Task.Run(() => {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var client = new WorkshopClient())
                {
                    string response = client.DownloadString("https://api.ipify.org/").Trim();
                    IPAddress address;
                    if (!IPAddress.TryParse(response,out address) || address.AddressFamily != AddressFamily.InterNetwork)
                        throw new InvalidOperationException(UiLanguage.Text("Geçerli bir dış IPv4 adresi alınamadı."));
                    return address.ToString();
                }
            });
            if (!IsDisposed) RefreshConnectionDetails();
        }
        catch (Exception e) { if (!IsDisposed) Report(e); }
        finally { if (!IsDisposed) discoverInternet.Enabled = true; }
    }

    void CopyConnection(string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        Clipboard.SetText(value);
        var feedback = new ToolTip();
        feedback.Show(UiLanguage.Text("Panoya kopyalandı"),workspace,12,4,1600);
        var timer = new System.Windows.Forms.Timer { Interval = 1700 };
        timer.Tick += delegate { timer.Dispose(); feedback.Dispose(); };
        timer.Start();
    }

    int[] CurrentPorts() { return Ports(File.Exists(IniPath) ? ReadIni() : ""); }
    static string LocalAddress()
    {
        var gateway = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().GatewayAddresses)
            .Select(g => g.Address)
            .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
        if (gateway == null) throw new InvalidOperationException(UiLanguage.Text("IPv4 ağ geçidi bulunamadı."));
        using (var socket = new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp))
        {
            socket.Connect(gateway,9);
            return ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
        }
    }
    async Task Map(bool remove)
    {
        var ports = CurrentPorts();
        string marker = "KnoxLauncher " + Environment.MachineName + " " + Profile;
        network.Text = UiLanguage.Text("Modem sorgulanıyor…");
        string result = await Task.Run(() => {
            string local = LocalAddress(), external = "";
            dynamic router = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.NATUPnP",true));
            dynamic mappings = router.StaticPortMappingCollection;
            if (mappings == null) throw new InvalidOperationException(UiLanguage.Text("UPnP eşleme tablosu alınamadı. Modeminde UPnP açık olmalı."));
            var results = new List<string>();
            foreach (int port in ports)
            {
                try
                {
                    dynamic existing = null;
                    foreach (object entry in mappings)
                    {
                        dynamic mapping = entry;
                        if ((int)mapping.ExternalPort == port && (string)mapping.Protocol == "UDP") { existing = mapping; break; }
                    }
                    if (remove)
                    {
                        if (existing != null && (string)existing.Description == marker && (string)existing.InternalClient == local)
                        { mappings.Remove(port,"UDP"); results.Add(port+UiLanguage.Text(" kaldırıldı")); }
                        else results.Add(port+UiLanguage.Text(" için bu profile ait eşleme bulunamadı"));
                    }
                    else
                    {
                        if (existing != null && ((string)existing.InternalClient != local || (int)existing.InternalPort != port || !(bool)existing.Enabled))
                        { results.Add(port+UiLanguage.Text(" başka bir eşlemeyle çakışıyor")); continue; }
                        dynamic mapping = existing ?? mappings.Add(port,"UDP",port,local,true,marker);
                        external = (string)mapping.ExternalIPAddress;
                        results.Add(port+UiLanguage.Text(" eşlendi"));
                    }
                }
                catch (Exception e) { results.Add(port+UiLanguage.Text(" başarısız (")+e.Message+")"); }
            }
            return string.Join(" • ",results)+"\r\nYerel adres "+local+":"+ports[0]+
                (external.Length == 0 ? "" : "  |  Modem WAN adresi "+external+":"+ports[0]);
        });
        network.Text = result;
        Log(result);
    }
    async Task Firewall()
    {
        int[] ports = CurrentPorts();
        string name = FirewallRuleName(ports);
        string args = "advfirewall firewall add rule name=\""+name+"\" dir=in action=allow protocol=UDP localport="+string.Join(",",ports)+" profile=any";
        using (var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe"),args) {
            Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden
        }))
        {
            await Task.Run(() => process.WaitForExit());
            if (process.ExitCode != 0) throw new InvalidOperationException(UiLanguage.Text("Windows güvenlik duvarı kuralı eklenemedi."));
        }
        network.Text = UiLanguage.Text("Windows gelen UDP izni eklendi • ") + string.Join(", ",ports);
        Log(network.Text);
    }
    internal static void Test()
    {
        TestModMerge();
        if (!InstallConfirmed("Success! App '380870' fully installed.") ||
            !InstallConfirmed("Success! App '380870' already up to date.") ||
            InstallConfirmed("ERROR! Failed to install app '380870' (Missing configuration)"))
            throw new Exception("SteamCMD result detection failed");
        string[] requested = WorkshopIds("123, https://steamcommunity.com/sharedfiles/filedetails/?id=456&x=1;123");
        var workshopResults = ParseWorkshopResponse(
            "{\"response\":{\"publishedfiledetails\":[{\"publishedfileid\":\"456\",\"result\":1,\"consumer_app_id\":108600,\"title\":\"Example\",\"description\":\"[b]Mod ID:[/b] First\\nMod ID: Second\"},{\"publishedfileid\":\"123\",\"result\":1,\"consumer_app_id\":440,\"title\":\"Other game\"}]}}",requested);
        if (requested.Length != 2 || workshopResults.Length != 1 || workshopResults[0].Id != "456" ||
            !workshopResults[0].ModIds.SequenceEqual(new[]{"First","Second"})) throw new Exception("Workshop lookup parsing failed");
        string ini = "# test\r\nDefaultPort=16261\r\nUDPPort=16262\r\nMap=Muldraugh, KY\r\n";
        string changed = Merge(ini,new Dictionary<string,string>{{"DefaultPort","17000"},{"Mods","First;Second"}});
        if (Ports(changed)[0] != 17000 || !changed.StartsWith("# test\r\n") || Value(Parse(changed),"Mods") != "First;Second" ||
            JoinItems("https://steamcommunity.com/sharedfiles/filedetails/?id=123\r\n456;123",true) != "123;456")
            throw new Exception("Self-test failed");
        var metadata = new Dictionary<string,Dictionary<string,string>>();
        ModOrder.AddOverrides(metadata,"[Patch]\r\nrequire=Library,Missing\r\nloadAfter=Base\r\n[Base]\r\nloadBefore=Patch\r\n[Library]\r\nloadFirst=on");
        var notices = new List<string>();
        if (!ModOrder.Sort(new[]{"Patch","Base","Library"},metadata,notices).SequenceEqual(new[]{"Library","Base","Patch"}) ||
            notices.Count != 1 || !notices[0].Contains("Missing")) throw new Exception("Mod load ordering failed");
        ModOrder.AddOverrides(metadata,"[Base]\nloadAfter=Patch");
        bool cycleDetected = false;
        try { ModOrder.Sort(new[]{"Patch","Base","Library"},metadata,new List<string>()); }
        catch (InvalidOperationException) { cycleDetected = true; }
        if (!cycleDetected) throw new Exception("Conflicting mod rules were accepted");
        const string sandboxSample = "SandboxVars = {\r\n    VERSION = 6,\r\n    -- 1 = Az\r\n    -- 2 = Çok\r\n    Loot = 2,\r\n    MyMod = {\r\n        Enabled = false, -- keep\r\n        Title = \"A\\\"B\",\r\n    },\r\n}\r\n";
        var sampleSettings = SandboxDocument.Read(sandboxSample);
        if (sampleSettings.Count != 3 || sampleSettings[0].Choices["2"] != "Çok" || sampleSettings[1].Group != "MyMod" ||
            SandboxDocument.Apply(sandboxSample,new Dictionary<SandboxDocument.Setting,string>{{sampleSettings[1],"true"}}) != sandboxSample.Replace("false","true"))
            throw new Exception("Sandbox parsing or lossless editing failed");
        var storedWorkshop = InstalledWorkshopVersions("\"AppWorkshop\" { \"WorkshopItemsInstalled\" { \"456\" { \"timeupdated\" \"100\" \"manifest\" \"11\" } } \"WorkshopItemDetails\" { \"456\" { \"timeupdated\" \"150\" } } }");
        if (storedWorkshop["456"] != 100 ||
            !WorkshopIsCurrent(new WorkshopItem { Id = "456", Updated = 100 },storedWorkshop,true) ||
            WorkshopIsCurrent(new WorkshopItem { Id = "456", Updated = 101 },storedWorkshop,true) ||
            WorkshopIsCurrent(new WorkshopItem { Id = "456", Updated = 100 },storedWorkshop,false))
            throw new Exception("Workshop version comparison failed");
        const string passwordFixture = "# test\r\nPassword=old\r\nPVP=true\r\n";
        if (WithJoinPassword(passwordFixture,"new=x") != passwordFixture.Replace("old","new=x") ||
            WithJoinPassword(passwordFixture,"") != passwordFixture.Replace("old",""))
            throw new Exception("Join password editing failed");
        var testWorkshop = Environment.GetEnvironmentVariable("KNOX_WORKSHOP_SAMPLE");
        if (!string.IsNullOrEmpty(testWorkshop))
        {
            var preview = ReadPreview(Path.Combine(testWorkshop,"3619862853"));
            if (preview == null || preview.Name != "ZombieBuddy" || preview.Image == null)
                throw new Exception("Installed Workshop name or thumbnail could not be read");
            preview.Image.Dispose();
        }
        if (AdminCommand("Example Player") != "setaccesslevel \"Example Player\" admin")
            throw new Exception("Admin command formatting failed");
        if (RevokeAdminCommand("Example Player",true) != "setaccesslevel \"Example Player\" user" ||
            RevokeAdminCommand("Example Player",false) != "setaccesslevel \"Example Player\" none")
            throw new Exception("Admin removal command formatting failed");
        string updateJson = "{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v1.54\",\"assets\":[{\"name\":\"KnoxLauncher-1.54-Windows-x64.zip\",\"browser_download_url\":\"https://github.com/DC-DN/Knox-Launcher/releases/download/v1.54/KnoxLauncher-1.54-Windows-x64.zip\",\"digest\":\"sha256:" + new string('a',64) + "\",\"size\":1024}]}";
        if (LauncherUpdate.Parse(updateJson.Replace("Knox-Launcher","Beacon-Launcher").Replace("KnoxLauncher-","BeaconLauncher-")).Version != new Version(1,54,0,0) ||
            LauncherUpdate.Parse(updateJson).Version != new Version(1,54,0,0) ||
            LauncherUpdate.ParseVersion("v1.9") >= LauncherUpdate.ParseVersion("v1.53") ||
            LauncherUpdate.Parse(updateJson.Replace("\"draft\":false","\"draft\":true")) != null ||
            LauncherUpdate.Parse(updateJson.Replace("\"prerelease\":false","\"prerelease\":true")) != null ||
            LauncherUpdate.Parse(updateJson.Replace("github.com/","example.com/")) != null ||
            LauncherUpdate.Parse(updateJson.Replace("sha256:","sha512:")) != null)
            throw new Exception("Launcher update release validation failed");
        if (ModerationCommand("Example Player",false) != "kickuser \"Example Player\"" ||
            ModerationCommand("Example Player",true) != "banuser \"Example Player\"")
            throw new Exception("Moderation command formatting failed");
        foreach (var invalidName in new[]{"", "player\nquit", "player\"", "player\\"})
        {
            bool rejected = false;
            try { ModerationCommand(invalidName,true); }
            catch (InvalidOperationException) { rejected = true; }
            if (!rejected) throw new Exception("Unsafe moderation target accepted");
        }
        string playerDbSample = Environment.GetEnvironmentVariable("KNOX_ADMIN_SAMPLE");
        if (!string.IsNullOrEmpty(playerDbSample))
        {
            var columns = LocalSqlite.Read(playerDbSample,"PRAGMA table_info(whitelist)",1);
            if (!columns.Any(row => row[0] == "username")) throw new Exception("Player database schema failed");
            ReadKnownPlayers(Path.GetDirectoryName(Path.GetDirectoryName(playerDbSample)),Path.GetFileNameWithoutExtension(playerDbSample));
        }
        UiLanguage.English = true;
        if (UiLanguage.Text("Sunucu ayarları") != "Server settings" || UiLanguage.Text("Tüm gruplar") != "All groups" ||
            UiLanguage.Text("server-ini-key") != "server-ini-key") throw new Exception("English localization failed");
        using (var englishWindow = new Launcher())
        {
            englishWindow.Size = englishWindow.MinimumSize;
            englishWindow.Show();
            Application.DoEvents();
            if (englishWindow.modPage.Text != "Mods" || !englishWindow.worldSelect.Text.StartsWith("Save:",StringComparison.Ordinal) && !englishWindow.worldSelect.Text.StartsWith("Select save",StringComparison.Ordinal) ||
                englishWindow.navigation.Values.Any(button => TextRenderer.MeasureText(button.Text,button.Font).Width +
                    button.Padding.Horizontal > button.Width))
                throw new Exception("English launcher labels or layout failed");
        }
        UiLanguage.English = false;
        if (DownloadModArt("https://example.com/preview.jpg") != null) throw new Exception("Non-Steam image URL accepted");
        var collectionFixture = ParseCollection("{\"response\":{\"collectiondetails\":[{\"publishedfileid\":\"12\",\"result\":1,\"children\":[{\"publishedfileid\":\"34\",\"filetype\":0},{\"publishedfileid\":\"56\",\"filetype\":2}]}]}}","12");
        var missingCollections = new List<string>();
        var collected = ExpandCollection("12",id => id == "12" ? collectionFixture : new[]{Tuple.Create("34",false),Tuple.Create("78",false),Tuple.Create("12",true)},missingCollections);
        if (!collected.SequenceEqual(new[]{"34","78"}) || missingCollections.Count != 0)
            throw new Exception("Collection import did not preserve order and remove duplicates");
        var resultIds = BrowseResultIds("<a href=\"https://steamcommunity.com/sharedfiles/filedetails/?id=123&amp;searchtext=abc\">A</a><a href=\"/workshop/filedetails?id=456\">B</a><a href=\"/workshop/filedetails/?id=123\">A</a>");
        if (!resultIds.SequenceEqual(new[]{"123","456"}) || !IsWorkshopLookup("123,456") || IsWorkshopLookup("ZombieBuddy") ||
            !IsWorkshopLookup("https://steamcommunity.com/sharedfiles/filedetails/?id=123")) throw new Exception("Workshop search routing failed");
        var form = new Launcher();
        form.ResetSandboxSource(sandboxSample);
        if (form.sandboxGrid.Rows.Count != 1 || !(form.sandboxGrid.Rows[0].Cells[2] is SandboxChoiceCell) ||
            !form.sandboxGrid.Rows[0].Cells[2].ToolTipText.Contains("2 = Çok"))
            throw new Exception("Vanilla sandbox view failed");
        form.SelectSandboxScope(true);
        if (form.sandboxGrid.Rows.Count != 2 || !ToggleSetting(form.sandboxGrid.Rows[0].Cells[2]) ||
            !form.sandboxGrid.Rows[0].Cells[0].ToolTipText.Contains("MyMod / Enabled") ||
            form.sandboxGrid.Rows[0].Cells[0].InheritedStyle.BackColor != Surface ||
            form.sandboxGrid.Rows[1].Cells[0].InheritedStyle.BackColor != form.sandboxGrid.AlternatingRowsDefaultCellStyle.BackColor)
            throw new Exception("Mod sandbox view failed");
        form.SelectSandboxScope(false);
        form.sandboxSearch.Text = "Loot";
        if (form.sandboxGrid.Rows.Count != 1 || !form.EditedSandbox().Contains("Enabled = true, -- keep"))
            throw new Exception("Sandbox filtering lost edits");
        var gameRoot = Environment.GetEnvironmentVariable("KNOX_GAME_SAMPLE");
        if (!string.IsNullOrWhiteSpace(gameRoot))
        {
            var gameKeys = ReadGameSandboxKeys(gameRoot);
            if (gameKeys == null || !gameKeys.Contains("Genel/Zombies") || !gameKeys.Contains("ZombieLore/Speed") ||
                gameKeys.Contains("MoreImmersiveVehicles/Enabled")) throw new Exception("Installed vanilla sandbox preset failed");
        }
        var samplePath = Environment.GetEnvironmentVariable("KNOX_SANDBOX_SAMPLE");
        if (!string.IsNullOrEmpty(samplePath) && SandboxDocument.Read(File.ReadAllText(samplePath)).Count < 100)
            throw new Exception("Real sandbox fixture did not load");
        form.connectionPorts = Ports("DefaultPort=17000\nUDPPort=17001");
        form.lanIp = "192.168.1.5";
        form.internetIp = "203.0.113.2";
        form.UpdateConnectionDetails();
        if (!form.lanDetails.Text.Contains("192.168.1.5:17000") || !form.internetDetails.Text.Contains("203.0.113.2:17000") ||
            !form.portDetails.Text.Contains("17001") || !form.copyInternet.Enabled ||
            AddressWithPort(null,form.connectionPorts).Length != 0) throw new Exception("Connection details failed");
        var tooltipComments = IniDescriptions("# First line\r\n# Second line\r\nPVP=true\r\n\r\nMaxPlayers=32");
        form.AddSettingRow("PVP","true",tooltipComments["PVP"]);
        if (!form.settings.Rows[0].Cells[0].ToolTipText.Contains("Second line") ||
            form.settings.Rows[0].Cells[0].ToolTipText != form.settings.Rows[0].Cells[1].ToolTipText ||
            tooltipComments.ContainsKey("MaxPlayers")) throw new Exception("INI hover descriptions failed");
        form.AddSettingRow("PauseEmpty","false");
        form.AddSettingRow("Password","true");
        form.AddSettingRow("MaxPlayers","32");
        if (!ToggleSetting(form.settings.Rows[0].Cells[1]) || Convert.ToString(form.settings.Rows[0].Cells[1].Value) != "false" ||
            !ToggleSetting(form.settings.Rows[1].Cells[1]) || Convert.ToString(form.settings.Rows[1].Cells[1].Value) != "true" ||
            ToggleSetting(form.settings.Rows[2].Cells[1]) || ToggleSetting(form.settings.Rows[3].Cells[1]))
            throw new Exception("Boolean settings controls did not preserve text and number fields");
        form.workshop.Text = "123;456;123";
        form.mods.Text = "First;Second;First";
        if (form.modTotals.Text != "Workshop öğesi: 2   •   Benzersiz etkin mod kimliği: 2")
            throw new Exception("Workshop and active mod counts must use unique IDs");
        form.mods.Clear();
        if (!form.modTotals.Text.EndsWith(": 0")) throw new Exception("Empty mod count failed");
        form.Show();
        Application.DoEvents();
        if (!string.IsNullOrEmpty(testWorkshop))
        {
            string previousFolder = form.folder.Text;
            form.folder.Text = new DirectoryInfo(testWorkshop).Parent.Parent.Parent.Parent.FullName;
            form.ShowPage(form.filesPage);
            form.BrowseFileRoot(testWorkshop);
            form.fileFilter.Text = "ZombieBuddy";
            if (!form.fileGrid.Rows.Cast<DataGridViewRow>().Any(row =>
                Convert.ToString(row.Cells[0].Value).Contains("3619862853") && row.Cells["art"].Value is Image))
                throw new Exception("Workshop file names, artwork, or filtering failed");
            form.folder.Text = previousFolder;
            form.ShowPage(form.home);
        }
        string previewDir = Environment.GetEnvironmentVariable("KNOX_THEME_PREVIEW");
        if (!string.IsNullOrWhiteSpace(previewDir) && !string.IsNullOrWhiteSpace(samplePath))
        {
            form.ShowPage(form.sandboxPage);
            form.ResetSandboxSource(File.ReadAllText(samplePath));
            form.sandboxSearch.Clear();
            Application.DoEvents();
            form.sandboxGrid.FirstDisplayedScrollingRowIndex = 100;
            if (form.sandboxGrid.FirstDisplayedScrollingRowIndex != 100) throw new Exception("Sandbox scrolling failed");
            form.sandboxGrid.FirstDisplayedScrollingRowIndex = 0;
            using (var bitmap = new Bitmap(form.Width,form.Height))
            {
                form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                bitmap.Save(Path.Combine(previewDir,"Sandbox.png"));
            }
            form.ShowPage(form.home);
            Application.DoEvents();
            using (var bitmap = new Bitmap(form.Width,form.Height))
            {
                form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                bitmap.Save(Path.Combine(previewDir,"Sunucu.png"));
            }
        }
        if (!form.folder.Visible || form.folder.Width < 300 || form.folder.Height <= 0 ||
            !form.start.Visible || form.start.PointToScreen(new Point(0,form.start.Height)).Y > form.folder.PointToScreen(Point.Empty).Y)
            throw new Exception("Server page fields or actions are misplaced");
        if (form.navigation.Count != 8) throw new Exception("Missing navigation pages");
        if (form.revokeAdmin == null || form.revokeAdmin.Parent != form.grantAdmin.Parent || form.revokeAdmin.Enabled)
            throw new Exception("Admin removal action missing or enabled while offline");
        foreach (var page in new[]{form.home,form.configuration,form.sandboxPage,form.modPage,form.networkPage,form.filesPage,form.adminPage,form.console})
        {
            form.navigation[page].PerformClick();
            Application.DoEvents();
            if (form.activePage != page || !page.Visible || page.Controls.Count == 0 ||
                form.navigation.Keys.Count(item => item.Visible) != 1 || form.pageHeading.Text != page.Text)
                throw new Exception("Navigation did not display the selected page");
        }
        form.ShowPage(form.networkPage);
        Application.DoEvents();
        var hosts = (TableLayoutPanel)form.networkPage.Controls[0];
        var hostTabBar = hosts.GetControlFromPosition(0,0);
        var hostContent = hosts.GetControlFromPosition(0,1);
        if (hostTabBar.Bottom > hostContent.Top) throw new Exception("Host tabs overlap");
        ((Button)hostTabBar.Controls[1]).PerformClick();
        Application.DoEvents();
        if (!form.tunnelAddress.Visible) throw new Exception("Tunnel host tab did not open");
        ((Button)hostTabBar.Controls[0]).PerformClick();
        if (form.tunnelAddress.Visible) throw new Exception("Direct host tab did not open");
        form.Size = form.MinimumSize;
        form.ShowPage(form.modPage);
        Application.DoEvents();
        var modLayout = (TableLayoutPanel)form.modPage.Controls[0].Controls[0];
        string savedWorkshop = form.workshop.Text;
        form.workshopCache["123456789"] = new WorkshopItem { Id = "123456789", Title = "Filter Test Alpha" };
        form.workshop.Text = "123456789;987654321";
        form.workshopFilter.Text = "test ALPHA";
        if (form.workshopList.Items.Count != 1 || (string)form.workshopList.Items[0] != "123456789")
            throw new Exception("Workshop name filter failed");
        form.workshopFilter.Text = "98765";
        if (form.workshopList.Items.Count != 1 || (string)form.workshopList.Items[0] != "987654321")
            throw new Exception("Workshop ID filter failed");
        form.workshopFilter.Text = "no matching mod";
        if (form.workshopList.Items.Count != 0 || form.workshop.Text != "123456789;987654321")
            throw new Exception("Workshop filter changed the underlying list");
        form.workshopFilter.Clear();
        if (form.workshopList.Items.Count != 2) throw new Exception("Clearing Workshop filter failed");
        form.workshopCache.Remove("123456789");
        form.workshop.Text = savedWorkshop;
        var modActions = modLayout.GetControlFromPosition(0,modLayout.GetRow(form.workshopList)+1);
        if (modLayout.Controls.OfType<SurfaceCard>().Any(card =>
            card.Controls.Cast<Control>().Any(x => x.Text == "Mod profilleri")))
            throw new Exception("Removed mod profiles section is still displayed");
        var listActions = modLayout.GetControlFromPosition(0,modLayout.GetRow(form.workshopList)+2);
        if (!listActions.Controls.Cast<Control>().Select(x => x.Text).SequenceEqual(new[] {
            "Modları kontrol et ve güncelle", "Mod dosyalarını aç" }))
            throw new Exception("Workshop actions are not grouped below the list");
        if (form.workshopQuery.Parent != null ||
            modLayout.Controls.OfType<FlowLayoutPanel>().SelectMany(row => row.Controls.Cast<Control>())
                .Any(x => x.Text == "Diskten yükle" || x.Text == "Steam’de aç" || x.Text == "Adları yenile"))
            throw new Exception("Removed mod import controls are still displayed");
        if (!modActions.Controls.Cast<Control>().Select(x => x.Text).SequenceEqual(new[] {
            "Mod ekle", "Seçili öğeyi kaldır", "Modları kaydet" }))
            throw new Exception("Primary mod actions are not ordered below the Workshop list");
        Application.DoEvents();
        form.ShowPage(form.home);
        Application.DoEvents();
        var homeLayout = (TableLayoutPanel)form.home.Controls[0];
        homeLayout.AutoScrollPosition = new Point(0,homeLayout.AutoScrollMinSize.Height);
        Application.DoEvents();
        if (homeLayout.Controls[homeLayout.Controls.Count-2].Bottom > homeLayout.ClientSize.Height)
            throw new Exception("End of server page cannot be scrolled into view");
        homeLayout.AutoScrollPosition = Point.Empty;
        foreach (var card in homeLayout.Controls.OfType<SurfaceCard>())
            if (card.Controls.Cast<Control>().Any(control => control.Bottom > card.ClientSize.Height - 2))
                throw new Exception("Card " + card.Size + " children " + string.Join(", ",card.Controls.Cast<Control>().Select(x => x.Bounds.ToString())));
        var authorCredit = form.sidebar.Controls["authorCredit"];
        if (!authorCredit.Visible || authorCredit.Text != "Made By D-D" ||
            authorCredit.Bottom > form.sidebar.ClientSize.Height ||
            form.navigation.Values.Any(button => button.Bottom > authorCredit.Top))
            throw new Exception("Author credit is clipped or overlaps navigation");
        foreach (var button in form.navigation.Values)
        {
            int textWidth = TextRenderer.MeasureText(button.Text,button.Font).Width;
            if (textWidth + button.Padding.Horizontal > button.Width ||
                button.Right > form.sidebar.ClientSize.Width)
                throw new Exception("Sidebar label is clipped: " + button.Text);
        }
        form.ShowPage(form.configuration);
        form.SetSettingsMode(true);
        if (!form.raw.Visible || form.settings.Visible) throw new Exception("Raw INI panel did not open");
        form.SetSettingsMode(false);
        if (form.raw.Visible || !form.settings.Visible) throw new Exception("Settings list panel did not open");
        form.ShowPage(form.console);
        form.Size = new Size(1240,840);
        Application.DoEvents();
        var consoleLayout = (TableLayoutPanel)form.console.Controls[0];
        var commandBar = consoleLayout.GetControlFromPosition(0,1);
        foreach (var size in new[]{form.Size,form.MinimumSize})
        {
            form.Size = size;
            Application.DoEvents();
            if (form.log.Height <= 0 || commandBar.Height <= 0 || form.log.Bottom > commandBar.Top)
                throw new Exception("Console log overlaps the command bar");
        }
        for (int i = 0; i < 100; i++) form.Log("Console line " + i);
        if (form.log.SelectionStart != form.log.TextLength) throw new Exception("Console is not following output");
        var batch = PrepareBatch(new[]{"@echo off","rem java -Xms16g -Xmx16g zombie.network.GameServer","echo %*","pause"},6).ToArray();
        if (batch.Length != 3 || !batch[1].EndsWith("-Xms2g -Xmx6g zombie.network.GameServer %*"))
            throw new Exception("Server script preparation failed");
        if (!ZombieBuddyServer.Selected(@"Other;\ZombieBuddy;Viewpoint") || ZombieBuddyServer.Selected("ZombieBuddyFake;Viewpoint"))
            throw new Exception("ZombieBuddy selection check failed");
        string zbCommand = ZombieBuddyServer.Inject(new[]{@"rem java zombie.network.GameServer",@""".\jre64\bin\java.exe"" -Xmx6g -cp %PZ_CLASSPATH% zombie.network.GameServer %1 %2"},"Test-1")[1];
        if (!zbCommand.Contains("policy=prompt,frontend=console") || !zbCommand.EndsWith("GameServer %1 %2") ||
            zbCommand.IndexOf("KnoxServerCompatibility.jar") > zbCommand.IndexOf("2.3.4/ZombieBuddy.jar"))
            throw new Exception("ZombieBuddy startup options invalid");
        bool duplicateRejected=false;
        try { ZombieBuddyServer.Inject(new[]{zbCommand},"Test-1"); } catch(InvalidOperationException) { duplicateRejected=true; }
        if(!duplicateRejected) throw new Exception("Duplicate Java agent was accepted");
        var promptLines=new List<string>();
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes("line\r\nAllow this Java mod to load? [y/n]: Save this decision to disk? [y/n]: final")))
        using(var reader=new StreamReader(stream)) ConsolePromptReader.Read(reader,promptLines.Add).GetAwaiter().GetResult();
        if(promptLines.Count!=4 || !promptLines[1].EndsWith("[y/n]: ") || promptLines[3]!="final")
            throw new Exception("Console approval prompt framing failed");
        using(var resource=typeof(Launcher).Assembly.GetManifestResourceStream("Knox.ServerCompatibility"))
            if(resource==null || resource.Length==0) throw new Exception("Missing embedded compatibility agent");
        string testHost; int testPort;
        ParseTunnelEndpoint("203.0.113.4:30000",out testHost,out testPort);
        if (testHost != "203.0.113.4" || testPort != 30000 ||
            !PrepareBatch(new[]{"java zombie.network.GameServer %1 %2"},6,true).Single().EndsWith("GameServer %*"))
            throw new Exception("Tunnel address or launch arguments failed");
        var vendorArguments = PrepareBatch(new[]{"java zombie.network.GameServer -statistic 0 %1 %2"},6).Single();
        if (!vendorArguments.EndsWith("%1 %2")) throw new Exception("Duplicate vendor arguments");
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"knox-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string fixtureProfiles = Path.Combine(dir,"Server");
            Directory.CreateDirectory(fixtureProfiles);
            string savedProfile = Path.Combine(fixtureProfiles,"autoprofile.ini");
            File.WriteAllText(savedProfile,"PVP=false\r\nWorkshopItems=123\r\nMods=Example\r\nMap=Muldraugh, KY\r\n");
            using (var profileWindow = new Launcher(dir))
            {
                profileWindow.profile.Text = "autoprofile";
                profileWindow.Show();
                profileWindow.ShowPage(profileWindow.configuration);
                if (!profileWindow.loaded || profileWindow.raw.Text.IndexOf("PVP=false",StringComparison.Ordinal) < 0)
                    throw new Exception("Saved server settings did not load automatically");
                profileWindow.settings.Rows[0].Cells[1].Value = "true";
                profileWindow.ShowPage(profileWindow.modPage);
                if (profileWindow.mods.Text != "Example" || !Equals(profileWindow.settings.Rows[0].Cells[1].Value,"true"))
                    throw new Exception("Mod navigation lost an unsaved edit");
                profileWindow.profile.Text = "missingprofile";
                profileWindow.ShowPage(profileWindow.configuration);
                if (profileWindow.loaded || profileWindow.settings.Rows.Count != 0)
                    throw new Exception("A new profile displays stale settings");
            }
            File.Delete(savedProfile);
            Directory.Delete(fixtureProfiles);
            var listValues = ModProfileValues("456;123;456","Library;Patch","Custom map;Muldraugh, KY");
            WriteModProfile(dir,"Çalışan Liste",listValues);
            var listFile = Path.Combine(dir,"Çalışan Liste.ini");
            var listReloaded = ReadModProfile(listFile);
            WriteModProfile(dir,"Fresh",BlankModProfile());
            var fresh = ReadModProfile(Path.Combine(dir,"Fresh.ini"));
            if (fresh["WorkshopItems"] != "" || fresh["Mods"] != "" || fresh["Map"] != "Muldraugh, KY" ||
                ReadModProfile(listFile)["Mods"] != "Library;Patch") throw new Exception("Clean mod profile replaced the old list");
            if (listReloaded["WorkshopItems"] != "456;123" || listReloaded["Mods"] != "Library;Patch" ||
                listReloaded["Map"] != "Custom map;Muldraugh, KY" || ValidModProfileName("../invalid"))
                throw new Exception("Mod profile round trip failed");
            string mockWorld = Path.Combine(dir,"mockworld");
            string mockArchive = Path.Combine(dir,"archive");
            Directory.CreateDirectory(mockWorld);
            File.WriteAllText(Path.Combine(mockWorld,"map.bin"),"world");
            ArchiveWorldEntries(new[]{mockWorld},mockArchive);
            string recovered = Path.Combine(mockArchive,"mockworld","map.bin");
            if (Directory.Exists(mockWorld) || File.ReadAllText(recovered) != "world" ||
                !AddSoftResetArgument("\".\\jre64\\bin\\java.exe\" -Xmx6g zombie.network.GameServer").Contains(" -Dsoftreset -Xmx6g"))
                throw new Exception("World archive or reset command failed");
            File.Delete(recovered);
            Directory.Delete(Path.GetDirectoryName(recovered));
            Directory.Delete(mockArchive);
            string savedWorld = Path.Combine(dir,"Reusable");
            Directory.CreateDirectory(savedWorld);
            string preservedIni = Path.Combine(dir,"Reusable.ini");
            string preservedSandbox = Path.Combine(dir,"Reusable_SandboxVars.lua");
            File.WriteAllText(preservedIni,"Mods=Existing");
            File.WriteAllText(preservedSandbox,"sandbox settings");
            string archiveDir = Path.Combine(dir,"Reusable_20261115_123456_silinen_abcdef");
            ArchiveWorldEntries(new[]{savedWorld},archiveDir);
            string pending = Path.Combine(dir,"Reusable.profile");
            if (!IsArchivedWorld("Reusable",dir,dir,pending) ||
                File.ReadAllText(preservedIni) != "Mods=Existing" || File.ReadAllText(preservedSandbox) != "sandbox settings")
                throw new Exception("World deletion did not preserve settings or hide the archived world");
            File.WriteAllText(pending,"");
            File.SetLastWriteTimeUtc(pending,Directory.GetLastWriteTimeUtc(archiveDir).AddSeconds(2));
            if (IsArchivedWorld("Reusable",dir,dir,pending)) throw new Exception("Recreating a world did not reactivate its name");
            Directory.Delete(Path.Combine(archiveDir,"Reusable"));
            Directory.Delete(archiveDir);
            string editPath = Path.Combine(dir,"sample.lua");
            byte[] originalBytes = new UTF8Encoding(true).GetPreamble().Concat(Utf8.GetBytes("-- test\r\nEnabled=true\r\n")).ToArray();
            File.WriteAllBytes(editPath,originalBytes);
            var document = LocalText.Read(File.ReadAllBytes(editPath));
            var unixDocument = LocalText.Read(Utf8.GetBytes("name=Test\nid=Example\n\n"));
            var classicDocument = LocalText.Read(Utf8.GetBytes("name=Test\rid=Example\r"));
            if (unixDocument.EditorText != "name=Test\r\nid=Example\r\n\r\n" ||
                Utf8.GetString(unixDocument.Encode(unixDocument.EditorText.Replace("Test","Changed"))) != "name=Changed\nid=Example\n\n" ||
                classicDocument.EditorText != "name=Test\r\nid=Example\r\n" ||
                Utf8.GetString(classicDocument.Encode(classicDocument.EditorText.Replace("Test","Changed"))) != "name=Changed\rid=Example\r")
                throw new Exception("File editor line breaks failed");
            ReplaceTextFile(editPath,document,document.Text.Replace("true","false"));
            if (!File.ReadAllBytes(editPath+".knox-backup").SequenceEqual(originalBytes) ||
                LocalText.Read(File.ReadAllBytes(editPath)).Text != "-- test\r\nEnabled=false\r\n")
                throw new Exception("File editor did not preserve content or backup");
            bool staleEditRejected = false;
            try { ReplaceTextFile(editPath,document,"-- stale edit"); }
            catch (InvalidOperationException) { staleEditRejected = true; }
            if (!staleEditRejected) throw new Exception("File editor overwrote an external change");
            form.BrowseFileRoot(dir);
            form.fileFilter.Text = "sample.lua";
            if (form.fileGrid.Rows.Count != 2) throw new Exception("File filtering failed");
            string file = Path.Combine(dir,"test.ini");
            WriteBackup(file,ini);
            WriteBackup(file,changed);
            WriteBackup(file,ini);
            if (File.ReadAllText(file) != ini || File.ReadAllText(file+".knox-backup") != changed)
                throw new Exception("Settings backup failed");
            File.WriteAllLines(Path.Combine(dir,"test.bat"),new[]{"@echo off","set /p line=","if not \"%line%\"==\"quit\" exit /b 9","exit /b 0"});
            using (var child = form.Launch(Environment.GetEnvironmentVariable("ComSpec"),"/d /c test.bat",dir))
            {
                form.server = child;
                form.RefreshState();
                if (form.stop.Enabled || !form.serverIndicator.Text.Contains("Başlatılıyor"))
                    throw new Exception("Startup status failed");
                form.ServerOutput("Confirm the password:");
                Application.DoEvents();
                if (form.stop.Enabled || !form.secret.Checked || form.passwordPrompt == null)
                    throw new Exception("Password prompt state failed");
                form.ServerOutput("*** SERVER STARTED ****");
                Application.DoEvents();
                if (!form.stop.Enabled || form.passwordPrompt != null || !form.serverIndicator.Text.Contains("Çevrimiçi"))
                    throw new Exception("Ready state failed");
                form.Stop();
                if (!form.stopping) throw new Exception("Shutdown request failed");
                if (!child.WaitForExit(5000)) { child.Kill(); throw new Exception("Console process timed out"); }
                if (child.ExitCode != 0) throw new Exception("Console process failed");
                form.server = null;
                form.RefreshState();
                if (!form.serverIndicator.Text.Contains("Çevrimdışı")) throw new Exception("Offline status failed");
            }
        }
        finally
        {
            foreach (string file in Directory.GetFiles(dir)) File.Delete(file);
            Directory.Delete(dir);
            form.Dispose();
        }
    }
}



















































































