using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed partial class Launcher
{
    readonly TextBox collectionQuery = new TextBox();

    void BuildCollectionImport(TableLayoutPanel modsLayout)
    {
        var card = AddCard(modsLayout,UiLanguage.Text("Koleksiyondan ekle"),196);
        Field(card,UiLanguage.Text("Steam Workshop koleksiyon bağlantısı"),collectionQuery,"");
        var add = ButtonFor(UiLanguage.Text("Koleksiyonu getir"),() => RunBusy(ImportCollection),true);
        Row(card,add);
        collectionQuery.KeyDown += (sender,e) => {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            if (add.Enabled) add.PerformClick();
        };
    }

    static Tuple<string,bool>[] ParseCollection(string json,string id)
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = 8*1024*1024 };
        var data = serializer.DeserializeObject(json) as Dictionary<string,object>;
        object response, records;
        if (data == null || !data.TryGetValue("response",out response) || !(response is Dictionary<string,object>) ||
            !((Dictionary<string,object>)response).TryGetValue("collectiondetails",out records) || !(records is object[])) return null;
        foreach (var record in ((object[])records).OfType<Dictionary<string,object>>())
        {
            object result, collection, children;
            if (!record.TryGetValue("publishedfileid",out collection) || Convert.ToString(collection) != id ||
                !record.TryGetValue("result",out result) || Convert.ToString(result) != "1") continue;
            if (!record.TryGetValue("children",out children) || !(children is object[])) return new Tuple<string,bool>[0];
            var items = new List<Tuple<string,bool>>();
            foreach (var child in ((object[])children).OfType<Dictionary<string,object>>())
            {
                object itemId, type;
                ulong number;
                if (!child.TryGetValue("publishedfileid",out itemId) ||
                    !ulong.TryParse(Convert.ToString(itemId),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out number) || number == 0) continue;
                child.TryGetValue("filetype",out type);
                items.Add(Tuple.Create(number.ToString(System.Globalization.CultureInfo.InvariantCulture),Convert.ToString(type) == "2"));
            }
            return items.ToArray();
        }
        return null;
    }

    static string[] ExpandCollection(string rootId,Func<string,Tuple<string,bool>[]> fetch,List<string> unavailable)
    {
        var collections = new HashSet<string>(StringComparer.Ordinal);
        var mods = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<string>();
        var pending = new Stack<Tuple<string,bool>>();
        pending.Push(Tuple.Create(rootId,true));
        while (pending.Count > 0)
        {
            var entry = pending.Pop();
            if (!entry.Item2)
            {
                if (mods.Add(entry.Item1)) ordered.Add(entry.Item1);
                continue;
            }
            if (!collections.Add(entry.Item1)) continue;
            var children = fetch(entry.Item1);
            if (children == null) { unavailable.Add(entry.Item1); continue; }
            for (int i = children.Length-1; i >= 0; i--) pending.Push(children[i]);
        }
        return ordered.ToArray();
    }

    async Task ImportCollection()
    {
        if (!loaded) LoadConfig();
        VerifyLoaded();
        string[] entered = WorkshopIds(collectionQuery.Text);
        if (entered.Length != 1) throw new InvalidOperationException(UiLanguage.Text("Tek bir Steam Workshop koleksiyon bağlantısı gir."));
        string id = entered[0];
        workshopStatus.Text = UiLanguage.Text("Steam koleksiyonu okunuyor…");
        var unavailable = new List<string>();
        try
        {
            string[] ids = await Task.Run(() => {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var client = new WorkshopClient())
                    return ExpandCollection(id, collection => {
                        var form = new NameValueCollection { {"collectioncount","1"}, {"publishedfileids[0]",collection} };
                        byte[] bytes = client.UploadValues("https://api.steampowered.com/ISteamRemoteStorage/GetCollectionDetails/v1/","POST",form);
                        return ParseCollection(Utf8.GetString(bytes),collection);
                    }, unavailable);
            });
            if (ids.Length == 0) throw new InvalidOperationException(UiLanguage.Text("Koleksiyon boş, erişilemiyor veya bir koleksiyon bağlantısı değil."));
            var items = await LookupWorkshop(ids);
            VerifyLoaded();
            foreach (var item in items) workshopCache[item.Id] = item;
            RenderWorkshopList();
            if (items.Length == 0) throw new InvalidOperationException(UiLanguage.Text("Koleksiyonda erişilebilir Project Zomboid modu bulunamadı."));
            ShowWorkshopResults(items,unavailable.Concat(ids.Except(items.Select(item => item.Id))).Distinct().ToArray(),true);
        }
        catch { RenderWorkshopList(); throw; }
    }
}
