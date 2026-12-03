using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed partial class Launcher
{
    Button modProfilePicker;
    string activeModProfile;
    readonly Label modProfileStatus = new Label();
    string ModProfilesDirectory { get { return Path.Combine(root,"ModProfiles"); } }

    void BuildModProfiles(TableLayoutPanel page)
    {
        var card = AddCard(page,UiLanguage.Text("Mod profilleri"),162);
        modProfilePicker = ButtonFor(UiLanguage.Text("Mod profili seç"),PickModProfile,true);
        Row(card,modProfilePicker,ButtonFor(UiLanguage.Text("Yeni boş profil"),() => SaveModProfileDialog(true),true),
            ButtonFor(UiLanguage.Text("Listeyi profil olarak kaydet"),() => SaveModProfileDialog(false),true));
        modProfileStatus.AutoSize = true;
        modProfileStatus.ForeColor = Muted;
        modProfileStatus.Margin = new Padding(4,4,4,5);
        AddRow(card,modProfileStatus);
    }

    static bool ValidModProfileName(string value)
    {
        return !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(value,@"\A[\p{L}\p{Nd} _-]{1,48}\z") &&
            !Regex.IsMatch(value,@"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z",RegexOptions.IgnoreCase);
    }

    static Dictionary<string,string> ModProfileValues(string workshopText,string modText,string mapText)
    {
        var values = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            {"WorkshopItems",JoinItems(workshopText,true)}, {"Mods",JoinItems(modText,false)}, {"Map",JoinItems(mapText,false)}
        };
        if (values["Map"].Length == 0) throw new InvalidOperationException(UiLanguage.Text("En az bir harita adı gir."));
        return values;
    }

    static void WriteModProfile(string directory,string name,Dictionary<string,string> values)
    {
        if (!ValidModProfileName(name) || name != name.Trim())
            throw new InvalidOperationException(UiLanguage.Text("Profil adı için harf, rakam, boşluk, _ veya - kullan."));
        Directory.CreateDirectory(directory);
        WriteBackup(Path.Combine(directory,name+".ini"),Merge("",values));
    }

    static Dictionary<string,string> ReadModProfile(string path)
    {
        var values = Parse(File.ReadAllText(path));
        if (!values.ContainsKey("WorkshopItems") || !values.ContainsKey("Mods") || !values.ContainsKey("Map"))
            throw new InvalidOperationException(UiLanguage.Text("Mod profili okunamadı."));
        return ModProfileValues(values["WorkshopItems"],values["Mods"],values["Map"]);
    }

    Dictionary<string,string> CurrentModProfile()
    {
        return ModProfileValues(workshop.Text,mods.Text,maps.Text);
    }

    void PickModProfile()
    {
        if (!loaded) LoadConfig();
        VerifyLoaded();
        var profiles = Directory.Exists(ModProfilesDirectory) ?
            Directory.GetFiles(ModProfilesDirectory,"*.ini").Where(path => ValidModProfileName(Path.GetFileNameWithoutExtension(path)))
                .OrderBy(path => Path.GetFileNameWithoutExtension(path),StringComparer.CurrentCultureIgnoreCase).ToArray() : new string[0];
        if (profiles.Length == 0)
        {
            modProfileStatus.Text = UiLanguage.Text("Henüz mod profili yok. Mevcut listeyi profil olarak kaydet.");
            return;
        }
        ShowDarkChoices(modProfilePicker,new Point(0,modProfilePicker.Height),profiles.Select(Path.GetFileNameWithoutExtension),
            index => Guard(() => LoadModProfile(profiles[index])));
    }

    void LoadModProfile(string path)
    {
        VerifyLoaded();
        var snapshot = ReadModProfile(path);
        if (!ConfirmModDraftReplacement()) return;
        ShowModProfile(Path.GetFileNameWithoutExtension(path),snapshot);
    }

    bool ConfirmModDraftReplacement()
    {
        var saved = Parse(originalIni);
        bool edited = JoinItems(workshop.Text,false) != Value(saved,"WorkshopItems") ||
            JoinItems(mods.Text,false) != Value(saved,"Mods") || JoinItems(maps.Text,false) != Value(saved,"Map");
        return !edited || MessageBox.Show(this,UiLanguage.Text("Listedeki kaydedilmemiş değişikliklerin yerine seçili profil yüklensin mi?"),Text,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    void ShowModProfile(string name,Dictionary<string,string> snapshot)
    {
        activeModProfile = name;
        workshop.Text = snapshot["WorkshopItems"].Replace(";",Environment.NewLine);
        mods.Text = snapshot["Mods"].Replace(";",Environment.NewLine);
        maps.Text = snapshot["Map"].Replace(";",Environment.NewLine);
        modProfileStatus.Text = name + "  •  " + UiLanguage.Text("Uygulamak için Modları kaydet’e bas.");
    }

    static Dictionary<string,string> BlankModProfile() { return ModProfileValues("","","Muldraugh, KY"); }

    void SaveModProfileDialog(bool createEmpty)
    {
        if (!loaded) LoadConfig();
        VerifyLoaded();
        if (createEmpty && !ConfirmModDraftReplacement()) return;
        var values = createEmpty ? BlankModProfile() : CurrentModProfile();
        using (var dialog = new Form { Text = UiLanguage.Text(createEmpty ? "Yeni boş profil" : "Mod profili kaydet"), Size = new Size(470,188),
            StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false,
            BackColor = Background, ForeColor = Ink, Font = Font, ShowInTaskbar = false, Icon = Icon })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(13) };
            dialog.Controls.Add(layout);
            var nameBox = new TextBox { MaxLength = 48 };
            Field(layout,UiLanguage.Text("Mod profili adı"),nameBox,createEmpty ? "" : activeModProfile ?? "");
            var save = ButtonFor(UiLanguage.Text("Kaydet"),() => {
                string name = nameBox.Text.Trim();
                if (!ValidModProfileName(name)) throw new InvalidOperationException(UiLanguage.Text("Profil adı için harf, rakam, boşluk, _ veya - kullan."));
                string path = Path.Combine(ModProfilesDirectory,name+".ini");
                if (createEmpty && File.Exists(path)) throw new InvalidOperationException(UiLanguage.Text("Bu adla bir mod profili zaten var."));
                if (File.Exists(path) && MessageBox.Show(dialog,UiLanguage.Text("Bu adla bir mod profili var. Üzerine yazılsın mı?"),dialog.Text,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                WriteModProfile(ModProfilesDirectory,name,values);
                if (createEmpty) ShowModProfile(name,values);
                else
                {
                    activeModProfile = name;
                    modProfileStatus.Text = name + "  •  " + UiLanguage.Text("Mod profili kaydedildi.");
                }
                dialog.DialogResult = DialogResult.OK;
            });
            var cancel = new SoftButton { Text = UiLanguage.Text("Vazgeç"), AutoSize = true, ForeColor = Ink, BackColor = Surface,
                DialogResult = DialogResult.Cancel };
            cancel.FlatAppearance.MouseOverBackColor = Hover;
            Row(layout,save,cancel);
            dialog.AcceptButton = save;
            dialog.CancelButton = cancel;
            dialog.ShowDialog(this);
        }
    }
}

