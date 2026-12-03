using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed partial class Launcher
{
    readonly DataGridView fileGrid = new DataGridView();
    readonly TextBox fileFilter = new TextBox();
    readonly Label filePathLabel = new Label();
    string fileRoot, fileDirectory;
    FileSystemInfo[] fileEntries = new FileSystemInfo[0];
    Button fileUp;

    void BuildFilesPage()
    {
        var layout = LayoutFor(filesPage);
        Row(layout,ButtonFor(UiLanguage.Text("Sunucu kurulumu"),() => BrowseFileRoot(ServerDir)),
            ButtonFor(UiLanguage.Text("Profil dosyaları"),() => BrowseFileRoot(Path.Combine(data,"Server"))),
            ButtonFor("Workshop",() => BrowseFileRoot(Path.Combine(ServerDir,"steamapps","workshop","content","108600"))),
            ButtonFor(UiLanguage.Text("Yerel modlar"),() => BrowseFileRoot(Path.Combine(data,"mods"))));
        filePathLabel.AutoSize = true;
        filePathLabel.MaximumSize = new Size(720,0);
        filePathLabel.ForeColor = Muted;
        AddRow(layout,filePathLabel);
        fileUp = ButtonFor(UiLanguage.Text("Üst klasör"),() => LoadFileDirectory(Path.GetDirectoryName(fileDirectory)));
        Row(layout,fileUp,ButtonFor(UiLanguage.Text("Yenile"),() => LoadFileDirectory(fileDirectory)),
            ButtonFor(UiLanguage.Text("Klasörü Gezginde aç"),() => ShowFileLocation(null)),
            ButtonFor(UiLanguage.Text("Seçileni Gezginde göster"),() => ShowFileLocation(SelectedFileEntry())),
            ButtonFor(UiLanguage.Text("Seçileni aç"),OpenFileEntry));
        Field(layout,UiLanguage.Text("Dosya, mod adı veya Workshop kimliği ara"),fileFilter,"");
        fileFilter.TextChanged += delegate { RenderFiles(); };
        fileGrid.Dock = DockStyle.Fill;
        fileGrid.MinimumSize = new Size(0,180);
        fileGrid.ReadOnly = true;
        fileGrid.MultiSelect = false;
        fileGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        fileGrid.RowHeadersVisible = false;
        fileGrid.AllowUserToAddRows = fileGrid.AllowUserToDeleteRows = false;
        fileGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        ThemeGrid(fileGrid);
        fileGrid.DefaultCellStyle.BackColor = Surface;
        fileGrid.DefaultCellStyle.ForeColor = Ink;
        fileGrid.Columns.Add("name",UiLanguage.Text("Ad"));
        fileGrid.Columns.Add("type",UiLanguage.Text("Tür"));
        fileGrid.Columns.Add("size",UiLanguage.Text("Boyut"));
        var art = new DataGridViewImageColumn { Name = "art", HeaderText = "", ImageLayout = DataGridViewImageCellLayout.Zoom,
            Visible = false, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = 56 };
        art.DefaultCellStyle.NullValue = null;
        fileGrid.Columns.Add(art);
        art.DisplayIndex = 0;
        fileGrid.Columns[0].FillWeight = 65;
        fileGrid.Columns[1].FillWeight = 20;
        fileGrid.Columns[2].FillWeight = 15;
        fileGrid.CellDoubleClick += (sender,e) => { if (e.RowIndex >= 0) Guard(OpenFileEntry); };
        fileGrid.KeyDown += (sender,e) => {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            Guard(OpenFileEntry);
        };
        layout.Controls.Add(fileGrid,0,layout.RowCount++);
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    }
    void BrowseFileRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException(UiLanguage.Text("Önce Sunucu sayfasında kurulum klasörünü seç."));
        fileRoot = Path.GetFullPath(path);
        if (fileFilter.TextLength != 0) fileFilter.Clear();
        LoadFileDirectory(fileRoot);
    }
    void LoadFileDirectory(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        fileDirectory = path;
        fileEntries = new FileSystemInfo[0];
        fileUp.Enabled = !string.Equals(fileDirectory,fileRoot,StringComparison.OrdinalIgnoreCase);
        filePathLabel.Text = path;
        try
        {
            if (Directory.Exists(path))
                fileEntries = new DirectoryInfo(path).EnumerateFileSystemInfos().OrderBy(entry => !(entry is DirectoryInfo))
                    .ThenBy(entry => entry.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
            else filePathLabel.Text += UiLanguage.Text("  •  Klasör henüz mevcut değil");
        }
        finally { RenderFiles(); }
    }
    void RenderFiles()
    {
        fileGrid.Rows.Clear();
        string query = fileFilter.Text.Trim();
        bool workshopFolders = string.Equals(fileDirectory,WorkshopContent,StringComparison.OrdinalIgnoreCase);
        fileGrid.Columns["art"].Visible = workshopFolders;
        foreach (var entry in fileEntries)
        {
            var file = entry as FileInfo;
            WorkshopPreview preview = workshopFolders && file == null ? PreviewFor(entry.Name) : null;
            string title = workshopFolders && file == null ? PreviewTitle(entry.Name,preview) : "";
            string display = title.Length == 0 ? entry.Name : title + "  [" + entry.Name + "]";
            if (display.IndexOf(query,StringComparison.CurrentCultureIgnoreCase) < 0) continue;
            int index = fileGrid.Rows.Add(display,file == null ? UiLanguage.Text("Klasör") : UiLanguage.Text("Dosya"),
                file == null || !file.Exists ? "" : file.Length.ToString("N0") + " B",preview == null ? null : preview.Image);
            fileGrid.Rows[index].Tag = entry;
            fileGrid.Rows[index].Height = workshopFolders ? 54 : 28;
            fileGrid.Rows[index].Cells[0].ToolTipText = display;
        }
    }
    FileSystemInfo SelectedFileEntry()
    {
        return fileGrid.CurrentRow == null ? null : fileGrid.CurrentRow.Tag as FileSystemInfo;
    }
    void ShowFileLocation(FileSystemInfo item)
    {
        string path = item == null ? fileDirectory : item.FullName;
        if (string.IsNullOrEmpty(path) || (!File.Exists(path) && !Directory.Exists(path)))
            throw new InvalidOperationException(UiLanguage.Text("Bu konum şu anda mevcut değil."));
        Process.Start("explorer.exe",item == null ? "\"" + path + "\"" : "/select,\"" + path + "\"");
    }
    void OpenFileEntry()
    {
        var selected = SelectedFileEntry();
        if (selected == null) return;
        if ((selected.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            ShowFileLocation(selected);
            return;
        }
        var file = selected as FileInfo;
        if (file == null)
        {
            LoadFileDirectory(selected.FullName);
            return;
        }
        if (file.Length > 2 * 1024 * 1024)
            throw new InvalidOperationException(UiLanguage.Text("Yerleşik düzenleyici en fazla 2 MB açar. Bu dosyayı Gezginde gösterebilirsin."));
        ShowFileEditor(file.FullName);
    }
    sealed class LocalText
    {
        public byte[] Bytes, Preamble;
        public Encoding Encoding;
        public string Text;
        public static LocalText Read(byte[] bytes)
        {
            var document = new LocalText { Bytes = bytes, Encoding = new UTF8Encoding(false,true), Preamble = new byte[0] };
            foreach (Encoding encoding in new Encoding[]{new UTF8Encoding(true,true),new UnicodeEncoding(false,true,true),new UnicodeEncoding(true,true,true)})
            {
                byte[] prefix = encoding.GetPreamble();
                if (!bytes.Take(prefix.Length).SequenceEqual(prefix)) continue;
                document.Encoding = encoding;
                document.Preamble = prefix;
                break;
            }
            try { document.Text = document.Encoding.GetString(bytes,document.Preamble.Length,bytes.Length-document.Preamble.Length); }
            catch (DecoderFallbackException) { throw new InvalidOperationException(UiLanguage.Text("Bu dosya UTF-8 veya BOM’lu UTF-16 metni olarak okunamadı.")); }
            if (document.Text.Any(c => char.IsControl(c) && c != '\r' && c != '\n' && c != '\t'))
                throw new InvalidOperationException(UiLanguage.Text("Bu dosya metin düzenleyicide açılamıyor."));
            return document;
        }
        static readonly Regex LineEnd = new Regex(@"\r\n|\r|\n");
        public string EditorText { get { return LineEnd.Replace(Text,"\r\n"); } }

        public byte[] Encode(string text)
        {
            if (text == EditorText) return Bytes;
            string[] oldEndings = LineEnd.Matches(Text).Cast<Match>().Select(match => match.Value).ToArray();
            string preferred = oldEndings.GroupBy(value => value).OrderByDescending(group => group.Count())
                .Select(group => group.Key).FirstOrDefault() ?? "\r\n";
            int index = 0;
            string restored = LineEnd.Replace(text,match => index < oldEndings.Length ? oldEndings[index++] : preferred);
            return Preamble.Concat(Encoding.GetBytes(restored)).ToArray();
        }
    }
    void ShowFileEditor(string path)
    {
        var original = LocalText.Read(File.ReadAllBytes(path));
        using (var dialog = new Form { Text = Path.GetFileName(path), Size = new Size(910,650), MinimumSize = new Size(560,360),
            BackColor = Background, ForeColor = Ink, Font = Font, StartPosition = FormStartPosition.CenterParent,
            Icon = Icon, ShowInTaskbar = false })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12) };
            dialog.Controls.Add(layout);
            Note(layout,path);
            bool canEdit = !Running && !busy;
            if (!canEdit) Note(layout,UiLanguage.Text("Sunucu çalışırken dosya salt okunur açılır."));
            var editor = new TextBox { AcceptsTab = true, AcceptsReturn = true, MaxLength = 0, ReadOnly = !canEdit };
            Editor(editor,layout);
            layout.SetCellPosition(editor,new TableLayoutPanelCellPosition(0,layout.RowCount++));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            string displayedText = original.EditorText;
            editor.Text = displayedText;
            editor.SelectionStart = 0;
            var save = new Button { Text = UiLanguage.Text("Kaydet"), BackColor = Accent, ForeColor = Background, AutoSize = true, Enabled = canEdit };
            var close = new Button { Text = UiLanguage.Text("Kapat"), BackColor = Surface, ForeColor = Ink, AutoSize = true, DialogResult = DialogResult.Cancel };
            save.Click += delegate {
                try
                {
                    if (editor.Modified && editor.Text != displayedText) ReplaceTextFile(path,original,editor.Text);
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception e) { MessageBox.Show(dialog,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            };
            dialog.FormClosing += (sender,e) => {
                if (canEdit && dialog.DialogResult != DialogResult.OK && editor.Modified && editor.Text != displayedText)
                    e.Cancel = MessageBox.Show(dialog,UiLanguage.Text("Kaydedilmemiş değişiklikleri bırakıp kapatılsın mı?"),Text,
                        MessageBoxButtons.YesNo,MessageBoxIcon.Question) != DialogResult.Yes;
            };
            Row(layout,save,close);
            dialog.CancelButton = close;
            dialog.KeyPreview = true;
            dialog.KeyDown += (sender,e) => {
                if (canEdit && e.Control && e.KeyCode == Keys.S) { e.SuppressKeyPress = true; save.PerformClick(); }
            };
            if (dialog.ShowDialog(this) == DialogResult.OK) LoadFileDirectory(fileDirectory);
        }
    }
    static void ReplaceTextFile(string path,LocalText original,string edited)
    {
        string temp = path + ".knox-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp,original.Encode(edited));
            if (!File.ReadAllBytes(path).SequenceEqual(original.Bytes))
                throw new InvalidOperationException(UiLanguage.Text("Dosya dışarıdan değişti. Kapatıp yeniden aç."));
            File.Replace(temp,path,path+".knox-backup");
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}



