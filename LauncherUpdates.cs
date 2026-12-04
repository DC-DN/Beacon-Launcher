using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class LauncherUpdate
{
    internal const string Api = "https://api.github.com/repos/DC-DN/Beacon-Launcher/releases/latest";
    internal sealed class Release { public Version Version; public string Url, Digest, Name; public long Size; }
    internal static Version ParseVersion(string tag)
    {
        Version value;
        if (!Version.TryParse((tag ?? "").TrimStart('v','V'),out value)) return null;
        return new Version(value.Major,value.Minor,Math.Max(0,value.Build),Math.Max(0,value.Revision));
    }
    internal static Release Parse(string json)
    {
        var data = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        if (Convert.ToBoolean(data["draft"]) || Convert.ToBoolean(data["prerelease"])) return null;
        var version = ParseVersion(Convert.ToString(data["tag_name"]));
        if (version == null) return null;
        foreach (var asset in ((System.Collections.IEnumerable)data["assets"]).Cast<Dictionary<string,object>>())
        {
            string name = Convert.ToString(asset["name"]);
            var package = System.Text.RegularExpressions.Regex.Match(name,@"\A(?:BeaconLauncher|KnoxLauncher)-([0-9.]+)-Windows-x64\.zip\z");
            if (!package.Success || ParseVersion(package.Groups[1].Value) != version) continue;
            Uri url;
            if (!Uri.TryCreate(Convert.ToString(asset["browser_download_url"]),UriKind.Absolute,out url) ||
                url.Scheme != "https" || url.Host != "github.com" ||
                !(url.AbsolutePath.StartsWith("/DC-DN/Beacon-Launcher/releases/download/",StringComparison.Ordinal) || url.AbsolutePath.StartsWith("/DC-DN/Knox-Launcher/releases/download/",StringComparison.Ordinal))) continue;
            object digest;
            if (!asset.TryGetValue("digest",out digest) || !System.Text.RegularExpressions.Regex.IsMatch(Convert.ToString(digest),@"\Asha256:[a-fA-F0-9]{64}\z")) continue;
            long size = Convert.ToInt64(asset["size"]);
            if (size <= 0 || size > 64*1024*1024) continue;
            return new Release { Version=version,Url=url.AbsoluteUri,Digest=Convert.ToString(digest).Substring(7),Name=name,Size=size };
        }
        return null;
    }
    internal static string Hash(string file)
    {
        using (var stream=File.OpenRead(file)) using (var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
    }
    internal static string Extract(string zip,string directory,Version expected)
    {
        using (var archive=ZipFile.OpenRead(zip))
        {
            var entries=archive.Entries.Where(x=>x.FullName==x.Name &&
                System.Text.RegularExpressions.Regex.IsMatch(x.Name,@"\A(?:BeaconLauncher|KnoxLauncher)-[0-9.]+\.exe\z")).ToArray();
            if (entries.Length!=1 || entries[0].Length>64*1024*1024) throw new InvalidDataException("Invalid update package");
            string path=Path.Combine(directory,"KnoxLauncher.update.exe");
            entries[0].ExtractToFile(path,true);
            if (AssemblyName.GetAssemblyName(path).Version!=expected) throw new InvalidDataException("Update version mismatch");
            return path;
        }
    }
    internal static void Replace(string source,string target)
    {
        string temporary=target+".update-"+Guid.NewGuid().ToString("N");
        File.Copy(source,temporary);
        try { File.Replace(temporary,target,target+".previous",true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    internal static void Apply(string[] args)
    {
        string target=args[1];
        try
        {
            try { using(var parent=Process.GetProcessById(int.Parse(args[2]))) { if(!parent.WaitForExit(120000)) return; } }
            catch(ArgumentException) { }
            if (!Hash(Application.ExecutablePath).Equals(args[4],StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Update hash mismatch");
            Exception last=null;
            for(int i=0;i<15;i++)
            {
                try { Replace(Application.ExecutablePath,target); last=null; break; }
                catch(IOException error) { last=error; System.Threading.Thread.Sleep(1000); }
            }
            if(last!=null) throw last;
            if(args[3]=="restart") Process.Start(new ProcessStartInfo(target) { WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=true });
        }
        catch(Exception error)
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath),"update-error.txt"),error.ToString());
            if(args[3]=="restart" && File.Exists(target)) Process.Start(target);
        }
    }
}

sealed partial class Launcher
{
    static bool startupUpdateChecked;
    string stagedLauncher, stagedLauncherHash;
    public void EnableLauncherUpdates()
    {
        FormClosed+=delegate {
            if(stagedLauncher==null || UiLanguage.Reopen) return;
            try {
                Process.Start(new ProcessStartInfo(stagedLauncher,"--apply-update \""+Application.ExecutablePath+"\" "+
                    Process.GetCurrentProcess().Id+" restart "+stagedLauncherHash) {
                    UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden });
            } catch(Exception error) { MessageBox.Show(error.Message,Text); }
        };
        if(startupUpdateChecked) return;
        startupUpdateChecked=true;
        CheckLauncherUpdate();
    }
    async void CheckLauncherUpdate()
    {
        try
        {
            var release=await Task.Run(()=> {
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
                using(var client=new WorkshopClient()) {
                    client.Headers[HttpRequestHeader.UserAgent]="KnoxLauncher/"+typeof(Launcher).Assembly.GetName().Version;
                    client.Headers[HttpRequestHeader.Accept]="application/vnd.github+json";
                    return LauncherUpdate.Parse(client.DownloadString(LauncherUpdate.Api));
                }
            });
            if(IsDisposed || Running || busy || release==null || release.Version<=typeof(Launcher).Assembly.GetName().Version) return;
            if(MessageBox.Show(this,string.Format(UiLanguage.Text("Yeni sürüm mevcut: v{0}. Şimdi güncellemek ister misiniz? Launcher yeniden başlatılacak."),release.Version.ToString(2)),
                UiLanguage.Text("Launcher güncellemesi"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
            using(var progress=new Form { Text=UiLanguage.Text("Launcher güncellemesi"),ClientSize=new Size(430,110),
                StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                ControlBox=false,ShowInTaskbar=false,BackColor=Chrome,ForeColor=Ink })
            {
                progress.Controls.Add(new Label { Text=UiLanguage.Text("Yeni launcher sürümü indiriliyor…"),AutoSize=true,Location=new Point(22,20) });
                progress.Controls.Add(new ProgressBar { Style=ProgressBarStyle.Marquee,Location=new Point(22,60),Size=new Size(386,18) });
                Exception failure=null;
                progress.Shown+=async delegate {
                    try {
                        string stage=await Task.Run(()=> {
                            string dir=Path.Combine(root,"LauncherUpdates",Guid.NewGuid().ToString("N"));
                            Directory.CreateDirectory(dir);
                            string zip=Path.Combine(dir,"release.zip");
                            using(var client=new WorkshopClient()) {
                                client.Headers[HttpRequestHeader.UserAgent]="KnoxLauncher";
                                client.DownloadFile(release.Url,zip);
                            }
                            if(new FileInfo(zip).Length!=release.Size || !LauncherUpdate.Hash(zip).Equals(release.Digest,StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("Update checksum mismatch");
                            return LauncherUpdate.Extract(zip,dir,release.Version);
                        });
                        stagedLauncherHash=LauncherUpdate.Hash(stage);
                        stagedLauncher=stage;
                    } catch(Exception error) { failure=error; }
                    finally { progress.Close(); }
                };
                progress.ShowDialog(this);
                if(failure!=null) {
                    Log(failure.Message);
                    MessageBox.Show(this,UiLanguage.Text("Güncelleme tamamlanamadı. Mevcut sürümü kullanmaya devam edebilirsiniz."),Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    return;
                }
            }
            if(stagedLauncher!=null) Close();
        }
        catch(Exception error) { if(!IsDisposed) Log(error.Message); }
    }
}
