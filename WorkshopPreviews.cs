using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

sealed partial class Launcher
{
    sealed class WorkshopPreview
    {
        public string Name;
        public Image Image;
    }
    readonly Dictionary<string,WorkshopPreview> previews = new Dictionary<string,WorkshopPreview>();
    readonly HashSet<string> artworkAttempted = new HashSet<string>();
    bool artworkEnabled, artworkBusy;
    string ArtworkDirectory { get { return Path.Combine(root,"WorkshopArtwork"); } }

    public void EnableWorkshopArtwork()
    {
        artworkEnabled = true;
        CompleteWorkshopArtwork();
    }

    async void CompleteWorkshopArtwork()
    {
        if (!artworkEnabled || artworkBusy || IsDisposed) return;
        artworkBusy = true;
        try
        {
            while (!IsDisposed)
            {
                var ids = workshop.Text.Split(new[]{';','\r','\n'},StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,@"\A[0-9]+\z"))
                    .Distinct().Where(id => !artworkAttempted.Contains(id)).Where(id => {
                        var preview = PreviewFor(id);
                        return preview == null || preview.Image == null || string.IsNullOrWhiteSpace(PreviewTitle(id,preview));
                    }).Take(50).ToArray();
                if (ids.Length == 0) break;
                foreach (var id in ids) artworkAttempted.Add(id);
                WorkshopItem[] items;
                try { items = await LookupWorkshop(ids); }
                catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.Message); continue; }
                foreach (var item in items)
                {
                    if (IsDisposed) return;
                    var art = await Task.Run(() => DownloadModArt(item.PreviewUrl));
                    if (IsDisposed) { if (art != null) art.Dispose(); return; }
                    var preview = PreviewFor(item.Id) ?? new WorkshopPreview();
                    preview.Name = item.Title;
                    if (preview.Image == null && art != null)
                    {
                        double scale = 44d / Math.Max(art.Width,art.Height);
                        preview.Image = new Bitmap(art,Math.Max(1,(int)(art.Width*scale)),Math.Max(1,(int)(art.Height*scale)));
                    }
                    if (art != null) art.Dispose();
                    previews[Path.Combine(WorkshopContent,item.Id)] = preview;
                    try
                    {
                        Directory.CreateDirectory(ArtworkDirectory);
                        File.WriteAllText(Path.Combine(ArtworkDirectory,item.Id+".txt"),item.Title,Utf8);
                        if (preview.Image != null) preview.Image.Save(Path.Combine(ArtworkDirectory,item.Id+".png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                    catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.Message); }
                    RenderWorkshopList();
                }
            }
        }
        finally { artworkBusy = false; }
    }
    string WorkshopContent { get { return Path.Combine(WorkshopDirectory,"content","108600"); } }

    WorkshopPreview PreviewFor(string id)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[0-9]+\z")) return null;
        string path = Path.Combine(WorkshopContent,id);
        WorkshopPreview result;
        if (!previews.TryGetValue(path,out result))
        {
            result = ReadPreview(path);
            try
            {
                string titlePath = Path.Combine(ArtworkDirectory,id+".txt");
                string imagePath = Path.Combine(ArtworkDirectory,id+".png");
                if (File.Exists(titlePath) || File.Exists(imagePath))
                {
                    result = result ?? new WorkshopPreview();
                    if (string.IsNullOrWhiteSpace(result.Name) && File.Exists(titlePath)) result.Name = File.ReadAllText(titlePath);
                    if (result.Image == null && File.Exists(imagePath)) result.Image = PreviewImage(imagePath);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (result != null) previews[path] = result;
        }
        return result;
    }
    string PreviewTitle(string id,WorkshopPreview preview)
    {
        WorkshopItem item;
        return workshopCache.TryGetValue(id,out item) ? item.Title : preview == null ? "" : preview.Name ?? "";
    }
    static WorkshopPreview ReadPreview(string item)
    {
        string modsDir = Path.Combine(item,"mods");
        if (!Directory.Exists(modsDir)) return null;
        try
        {
            var candidates = new List<Tuple<string,string>>();
            foreach (string mod in Directory.EnumerateDirectories(modsDir))
            foreach (string dir in new[]{Path.Combine(mod,"common"),Path.Combine(mod,"42"),mod,Path.Combine(mod,"41")})
            {
                string info = Path.Combine(dir,"mod.info");
                if (!File.Exists(info)) continue;
                var fields = Parse(File.ReadAllText(info));
                string title = Value(fields,"name");
                if (title.Length == 0) continue;
                string art = new[]{Value(fields,"poster"),Value(fields,"icon"),"poster.png","icon.png"}
                    .Where(name => name.Length > 0 && name == Path.GetFileName(name))
                    .SelectMany(name => new[]{Path.Combine(dir,name),Path.Combine(mod,name),Path.Combine(mod,"common",name)})
                    .FirstOrDefault(File.Exists);
                candidates.Add(Tuple.Create(title,art));
            }
            var best = candidates.OrderBy(entry => entry.Item1.Length).ThenByDescending(entry => entry.Item2 != null).FirstOrDefault();
            return best == null ? null : new WorkshopPreview { Name = best.Item1, Image = PreviewImage(best.Item2) };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
    }
    static Image PreviewImage(string path)
    {
        if (path == null) return null;
        try
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 16 * 1024 * 1024) return null;
                using (var source = Image.FromStream(stream))
                {
                    double scale = 44d / Math.Max(source.Width,source.Height);
                    return new Bitmap(source,Math.Max(1,(int)(source.Width*scale)),Math.Max(1,(int)(source.Height*scale)));
                }
            }
        }
        catch (ArgumentException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (OutOfMemoryException) { return null; }
    }
    void DrawWorkshopItem(object sender,DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= workshopList.Items.Count) return;
        string id = (string)workshopList.Items[e.Index];
        var preview = PreviewFor(id);
        string title = PreviewTitle(id,preview);
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var fill = new SolidBrush(selected ? Selection : e.Index%2 == 0 ? Surface : Chrome))
            e.Graphics.FillRectangle(fill,e.Bounds);
        if (selected) using (var accent = new SolidBrush(Accent)) e.Graphics.FillRectangle(accent,e.Bounds.Left,e.Bounds.Top,3,e.Bounds.Height);
        using (var divider = new Pen(Border)) e.Graphics.DrawLine(divider,e.Bounds.Left+14,e.Bounds.Bottom-1,e.Bounds.Right-14,e.Bounds.Bottom-1);
        if (preview != null && preview.Image != null)
            e.Graphics.DrawImageUnscaled(preview.Image,e.Bounds.Left+12+(44-preview.Image.Width)/2,e.Bounds.Top+11+(44-preview.Image.Height)/2);
        else DrawNavigationIcon(e.Graphics,new Point(e.Bounds.Left+24,e.Bounds.Top+24),3,Muted);
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        int x = e.Bounds.Left+71, width = Math.Max(0,e.Bounds.Width-85);
        TextRenderer.DrawText(e.Graphics,title.Length == 0 ? UiLanguage.Text("Workshop öğesi") : title,Font,new Rectangle(x,e.Bounds.Top+10,width,23),Ink,flags);
        TextRenderer.DrawText(e.Graphics,id,Font,new Rectangle(x,e.Bounds.Top+34,width,21),Muted,flags);
        e.DrawFocusRectangle();
    }
    void OpenSelectedWorkshopFolder()
    {
        string id = SelectedWorkshopId();
        if (id == null) return;
        string path = Path.Combine(WorkshopContent,WorkshopIds(id).Single());
        if (!Directory.Exists(path)) throw new InvalidOperationException(UiLanguage.Text("Bu Workshop öğesi henüz sunucuya indirilmedi."));
        BrowseFileRoot(WorkshopContent);
        LoadFileDirectory(path);
        ShowPage(filesPage);
    }
}

