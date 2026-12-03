using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

static class ZombieBuddyServer
{
    internal const string Version = "2.3.4";
    internal const string Digest = "EB79B9876332010733A8E0D7CE4FE0377846059A9E28859029E2A0FB449F6CF2";
    const string Download = "https://github.com/zed-0xff/ZombieBuddy/releases/download/v2.3.4/ZombieBuddy.jar";
    sealed class RuntimeClient : WebClient
    {
        protected override WebRequest GetWebRequest(Uri address)
        {
            var request=base.GetWebRequest(address);
            request.Timeout=45000;
            var http=request as HttpWebRequest;
            if(http!=null) http.ReadWriteTimeout=45000;
            return request;
        }
    }
    internal static bool Selected(string mods)
    {
        return (mods ?? "").Split(';').Any(id => id.Trim().TrimStart('\\','/').Equals("ZombieBuddy",StringComparison.OrdinalIgnoreCase));
    }
    internal static string[] Inject(IEnumerable<string> source,string profile)
    {
        if (!Regex.IsMatch(profile,@"\A[A-Za-z0-9_-]+\z")) throw new InvalidDataException("Invalid profile name");
        int commands=0;
        var result=new List<string>();
        foreach(string original in source) {
            string line=original;
            if (!Regex.IsMatch(line,@"^\s*(?:@?rem\b|::)",RegexOptions.IgnoreCase) &&
                line.IndexOf("zombie.network.GameServer",StringComparison.OrdinalIgnoreCase)>=0) {
                var java=Regex.Match(line,@"^(\s*@?(?:""[^""\r\n]*java(?:\.exe)?""|[^\s""]*java(?:\.exe)?))(?=\s)",RegexOptions.IgnoreCase);
                if(!java.Success || line.TrimEnd().EndsWith("^")) throw new InvalidDataException("Unsupported dedicated server Java command");
                // Do not combine with an independently configured agent/policy. The vendor script is left untouched.
                if(Regex.IsMatch(line,@"-javaagent:|-agentlib:zbNative|-agentpath:",RegexOptions.IgnoreCase))
                    throw new InvalidOperationException("StartServer64.bat already contains a Java agent. Restore the original server startup script before using Knox ZombieBuddy support.");
                string options=" -javaagent:.knox-zombie-buddy/KnoxServerCompatibility.jar"+
                    " -javaagent:.knox-zombie-buddy/2.3.4/ZombieBuddy.jar=policy=prompt,frontend=console,config_dir=.knox-zombie-buddy/profiles/"+profile;
                line=line.Insert(java.Length,options);
                commands++;
            }
            result.Add(line);
        }
        if(commands!=1) throw new InvalidDataException("Expected one dedicated server Java command");
        return result.ToArray();
    }
    internal static void Prepare(string serverDirectory,IEnumerable<string> candidates)
    {
        string dir=Path.Combine(serverDirectory,".knox-zombie-buddy"), runtime=Path.Combine(dir,Version);
        Directory.CreateDirectory(runtime);
        string target=Path.Combine(runtime,"ZombieBuddy.jar");
        if(!File.Exists(target) || LauncherUpdate.Hash(target)!=Digest) {
            string temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                string local=candidates.FirstOrDefault(path=>File.Exists(path) && LauncherUpdate.Hash(path)==Digest);
                if(local!=null) File.Copy(local,temporary);
                else {
                    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
                    using(var client=new RuntimeClient()) {
                        client.Headers[HttpRequestHeader.UserAgent]="KnoxLauncher";
                        client.DownloadFile(Download,temporary);
                    }
                }
                if(LauncherUpdate.Hash(temporary)!=Digest) throw new InvalidDataException("ZombieBuddy SHA-256 verification failed");
                if(File.Exists(target)) File.Replace(temporary,target,null); else File.Move(temporary,target);
            } finally { if(File.Exists(temporary)) File.Delete(temporary); }
        }
        string helper=Path.Combine(dir,"KnoxServerCompatibility.jar");
        using(var resource=typeof(ZombieBuddyServer).Assembly.GetManifestResourceStream("Knox.ServerCompatibility")) {
            if(resource==null) throw new InvalidDataException("Knox server compatibility resource is missing");
            using(var buffer=new MemoryStream()) {
                resource.CopyTo(buffer);
                byte[] bytes=buffer.ToArray();
                if(!File.Exists(helper) || !File.ReadAllBytes(helper).SequenceEqual(bytes)) File.WriteAllBytes(helper,bytes);
            }
        }
    }
}

sealed partial class Launcher
{
    async Task<string[]> PrepareZombieBuddy(string[] lines)
    {
        string savedMods=File.Exists(IniPath) ? Value(Parse(File.ReadAllText(IniPath)),"Mods") : "";
        if(!ZombieBuddyServer.Selected(savedMods)) return lines;
        string[] prepared=ZombieBuddyServer.Inject(lines,Profile);
        string serverDirectory=ServerDir;
        var candidates=new List<string> {
            Path.Combine(serverDirectory,"steamapps","workshop","content","108600","3619862853","mods","ZombieBuddy","libs","ZombieBuddy.jar"),
            Path.Combine(serverDirectory,"ZombieBuddy.jar"),
            Path.Combine(data,"mods","ZombieBuddy","libs","ZombieBuddy.jar")
        };
        foreach(string library in ModOrder.SteamLibraries())
            candidates.Add(Path.Combine(library,"steamapps","workshop","content","108600","3619862853","mods","ZombieBuddy","libs","ZombieBuddy.jar"));
        Log(UiLanguage.Text("ZombieBuddy sunucu desteği hazırlanıyor…"));
        await Task.Run(()=>ZombieBuddyServer.Prepare(serverDirectory,candidates));
        Log(UiLanguage.Text("ZombieBuddy 2.3.4 etkin. İstemci Java bileşenleri atlanır; yeni Java modları için Konsol'da güven onayı gerekir."));
        return prepared;
    }
}
