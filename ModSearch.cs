using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Launcher
{
    async Task<WorkshopItem[]> SearchMods(string query)
    {
        string[] ids = IsWorkshopLookup(query) ? WorkshopIds(query) : await Task.Run(() => {
            var local = LocalModIdMatches(query.TrimStart('\\'));
            if (local.Length > 0) return local;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var client = new WorkshopClient())
            {
                client.Encoding = Utf8;
                return BrowseResultIds(client.DownloadString("https://steamcommunity.com/workshop/browse/?appid=108600&section=readytouseitems&browsesort=textsearch&searchtext=" + Uri.EscapeDataString(query)));
            }
        });
        return ids.Length == 0 ? new WorkshopItem[0] : await LookupWorkshop(ids);
    }

    static Bitmap DownloadModArt(string url)
    {
        Uri uri;
        if (!Uri.TryCreate(url,UriKind.Absolute,out uri) || uri.Scheme != "https" ||
            !(uri.Host.EndsWith(".steamusercontent.com",StringComparison.OrdinalIgnoreCase) ||
              uri.Host.EndsWith(".steamstatic.com",StringComparison.OrdinalIgnoreCase) ||
              uri.Host.Equals("steamuserimages-a.akamaihd.net",StringComparison.OrdinalIgnoreCase))) return null;
        try
        {
            using (var client = new WorkshopClient())
            using (var source = new MemoryStream(client.DownloadData(uri)))
            {
                if (source.Length > 8*1024*1024) return null;
                using (var art = Image.FromStream(source))
                {
                    double scale = 54d / Math.Max(art.Width,art.Height);
                    return new Bitmap(art,Math.Max(1,(int)(art.Width*scale)),Math.Max(1,(int)(art.Height*scale)));
                }
            }
        }
        catch (WebException) { return null; }
        catch (ArgumentException) { return null; }
        catch (OutOfMemoryException) { return null; }
    }

    void OpenModSearch()
    {
        if (!loaded) LoadConfig();
        VerifyLoaded();
        using (var dialog = new Form { Text = UiLanguage.Text("Mod ara"), Size = new Size(730,490), MinimumSize = new Size(540,350),
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, BackColor = Background, ForeColor = Ink, Font = Font, Icon = Icon })
        using (var debounce = new Timer { Interval = 450 })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
            dialog.Controls.Add(layout);
            var query = new TextBox();
            Field(layout,UiLanguage.Text("Mod adı veya kimliği yaz"),query,"");
            var message = new Label { AutoSize = true, ForeColor = Muted };
            AddRow(layout,message);
            var grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
            ThemeGrid(grid);
            grid.RowTemplate.Height = 60;
            grid.Columns.Add(new DataGridViewImageColumn { Name = "art", HeaderText = "", Width = 65,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None, ImageLayout = DataGridViewImageCellLayout.Zoom,
                DefaultCellStyle = new DataGridViewCellStyle { NullValue = null } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = UiLanguage.Text("Ad"), FillWeight = 65 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Workshop ID", FillWeight = 20 });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", FillWeight = 15, FlatStyle = FlatStyle.Popup });
            layout.Controls.Add(grid,0,layout.RowCount++);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var ownedImages = new List<Bitmap>();
            Action clear = () => {
                grid.Rows.Clear();
                foreach (var image in ownedImages) image.Dispose();
                ownedImages.Clear();
            };
            int searchVersion = 0;
            query.TextChanged += delegate {
                searchVersion++;
                debounce.Stop();
                clear();
                message.Text = "";
                if (query.Text.Trim().Length >= 2) debounce.Start();
            };
            debounce.Tick += async delegate {
                debounce.Stop();
                int version = searchVersion;
                message.Text = UiLanguage.Text("Steam Workshop sorgulanıyor…");
                try
                {
                    var found = await SearchMods(query.Text.Trim());
                    if (dialog.IsDisposed || version != searchVersion) return;
                    var current = new HashSet<string>(WorkshopIds(workshop.Text));
                    foreach (var item in found)
                    {
                        workshopCache[item.Id] = item;
                        var local = PreviewFor(item.Id);
                        int index = grid.Rows.Add(local == null ? null : local.Image,item.Title,item.Id,
                            UiLanguage.Text(current.Contains(item.Id) ? "Listede" : "Ekle"));
                        grid.Rows[index].Tag = item;
                    }
                    message.Text = found.Length == 0 ? UiLanguage.Text("Aramaya uyan Workshop öğesi bulunamadı.") : "";
                    foreach (DataGridViewRow row in grid.Rows.Cast<DataGridViewRow>().ToArray())
                    {
                        if (row.Cells[0].Value != null) continue;
                        var item = (WorkshopItem)row.Tag;
                        var image = await Task.Run(() => DownloadModArt(item.PreviewUrl));
                        if (dialog.IsDisposed || version != searchVersion) { if (image != null) image.Dispose(); return; }
                        if (image != null) { ownedImages.Add(image); row.Cells[0].Value = image; }
                    }
                }
                catch (Exception e) { if (!dialog.IsDisposed && version == searchVersion) message.Text = e.Message; }
            };
            grid.CellContentClick += (sender,e) => {
                if (e.RowIndex < 0 || e.ColumnIndex != 3) return;
                var row = grid.Rows[e.RowIndex];
                var item = (WorkshopItem)row.Tag;
                try
                {
                    VerifyLoaded();
                    var existing = WorkshopIds(workshop.Text);
                    if (existing.Contains(item.Id)) return;
                    workshop.Text = string.Join(Environment.NewLine,existing.Concat(new[]{item.Id}));
                    mods.Text = JoinItems(mods.Text+";"+string.Join(";",item.ModIds),false).Replace(";",Environment.NewLine);
                    row.Cells[3].Value = UiLanguage.Text("Listede");
                    message.Text = UiLanguage.Text("Seçilen öğeler listeye eklendi. Uygulamak için Modları kaydet’e bas.");
                }
                catch (Exception error) { message.Text = error.Message; }
            };
            dialog.FormClosed += delegate { searchVersion++; debounce.Stop(); clear(); };
            dialog.ActiveControl = query;
            dialog.ShowDialog(this);
        }
    }
}

