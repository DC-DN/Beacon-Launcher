using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

static class UiLanguage
{
    static readonly string preference = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KnoxLauncher","language.txt");
    static readonly Dictionary<string,string> translations = LoadTranslations();
    internal static bool English;
    internal static bool Reopen;
    internal static Rectangle PreviousBounds;
    internal static int PreviousPage;

    static Dictionary<string,string> LoadTranslations()
    {
        var values = new Dictionary<string,string>(StringComparer.Ordinal);
        using (var stream = typeof(UiLanguage).Assembly.GetManifestResourceStream("Knox.Translations"))
        using (var reader = new StreamReader(stream))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                int separator = line.IndexOf('|');
                if (separator > 0) values[line.Substring(0,separator).Replace("‖","||")] = line.Substring(separator+1).Replace("‖","||");
            }
        }
        return values;
    }

    internal static void LoadPreference()
    {
        try { English = File.Exists(preference) && File.ReadAllText(preference).Trim() == "en"; }
        catch (IOException) { English = false; }
        catch (UnauthorizedAccessException) { English = false; }
    }

    internal static void SavePreference(bool english)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(preference));
        File.WriteAllText(preference,english ? "en" : "tr");
    }

    internal static string Text(string turkish)
    {
        string translated;
        return English && translations.TryGetValue(turkish,out translated) ? translated : turkish;
    }
}

sealed partial class Launcher
{
    string languageWindowPreferences;
    void CaptureLanguageWindowPreferences() { languageWindowPreferences = CurrentLanguageWindowPreferences(); }
    string CurrentLanguageWindowPreferences()
    {
        return string.Join("\n",new[]{folder.Text,profile.Text,branch.Text,memory.Text,auto.Checked.ToString()});
    }
    bool HasLanguageSwitchEdits()
    {
        if (joinPassword.Modified || raw.Modified || sandbox.Modified || sandboxChanges.Count != 0 ||
            settings.IsCurrentCellDirty || sandboxGrid.IsCurrentCellDirty ||
            languageWindowPreferences != CurrentLanguageWindowPreferences()) return true;
        if (!loaded) return false;
        var stored = Parse(originalIni);
        return new[]{workshop,mods,maps}.Zip(new[]{"WorkshopItems","Mods","Map"},(control,key) =>
            JoinItems(control.Text,false) != Value(stored,key)).Any(changed => changed) ||
            settings.Rows.Cast<DataGridViewRow>().Any(row => Value(stored,Convert.ToString(row.Cells[0].Value)) != Convert.ToString(row.Cells[1].Value));
    }

    void AddLanguagePicker(Panel header)
    {
        var flags = new[]{DrawLanguageFlag(false),DrawLanguageFlag(true)};
        var picker = ButtonFor(UiLanguage.English ? "English  ⌄" : "Türkçe  ⌄",() => {});
        picker.AutoSize = false;
        picker.Size = new Size(123,36);
        picker.TextAlign = ContentAlignment.MiddleLeft;
        picker.Image = flags[UiLanguage.English ? 1 : 0];
        picker.AccessibleName = "Language";
        picker.Click += delegate {
            ShowDarkChoices(picker,new Point(0,picker.Height),new[]{"Türkçe","English"},
                index => Guard(() => ChangeLanguage(index == 1)),flags);
        };
        var label = new Label { Text = "Language", AutoSize = true, ForeColor = Muted };
        header.Controls.Add(label);
        header.Controls.Add(picker);
        header.Disposed += delegate { foreach (Image flag in flags) flag.Dispose(); };
        Action place = () => {
            picker.Location = new Point(Math.Max(5,header.ClientSize.Width-picker.Width-22),18);
            label.Location = new Point(picker.Left-label.PreferredWidth-9,picker.Top+(picker.Height-label.PreferredHeight)/2);
        };
        header.SizeChanged += delegate { place(); };
        picker.SizeChanged += delegate { place(); };
        place();
    }

    static Image DrawLanguageFlag(bool english)
    {
        var flag = new Bitmap(22,15);
        using (var g = Graphics.FromImage(flag))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var red = Color.FromArgb(203,28,47);
            g.Clear(english ? Color.FromArgb(18,35,82) : red);
            if (english)
            {
                using (var white = new Pen(Color.White,3))
                using (var scarlet = new Pen(red,1.2f))
                {
                    g.DrawLine(white,0,0,22,15);
                    g.DrawLine(white,0,15,22,0);
                    g.DrawLine(scarlet,0,0,22,15);
                    g.DrawLine(scarlet,0,15,22,0);
                }
                g.FillRectangle(Brushes.White,8,0,6,15);
                g.FillRectangle(Brushes.White,0,5,22,5);
                using (var scarlet = new SolidBrush(red))
                {
                    g.FillRectangle(scarlet,9.5f,0,3,15);
                    g.FillRectangle(scarlet,0,6,22,3);
                }
            }
            else
            {
                g.FillEllipse(Brushes.White,4,3,9,9);
                using (var fill = new SolidBrush(red)) g.FillEllipse(fill,6.7f,3.7f,7.5f,7.5f);
                var star = new PointF[10];
                for (int i = 0; i < star.Length; i++)
                {
                    double angle = Math.PI + i*Math.PI/5;
                    double radius = i%2 == 0 ? 2.7 : 1.05;
                    star[i] = new PointF((float)(14.6+Math.Cos(angle)*radius),(float)(7.5+Math.Sin(angle)*radius));
                }
                g.FillPolygon(Brushes.White,star);
            }
        }
        return flag;
    }

    void ChangeLanguage(bool english)
    {
        UiLanguage.SavePreference(english);
        if (english == UiLanguage.English) return;
        if (busy || Running || HasLanguageSwitchEdits())
        {
            MessageBox.Show(this,UiLanguage.Text("Dil değişikliği launcher yeniden açıldığında uygulanacak."),Text);
            return;
        }
        UiLanguage.PreviousBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        UiLanguage.PreviousPage = Array.IndexOf(new[]{home,configuration,sandboxPage,modPage,networkPage,filesPage,adminPage,console},activePage);
        UiLanguage.Reopen = true;
        Close();
    }

    internal void RestoreLanguageWindow()
    {
        if (UiLanguage.PreviousBounds.IsEmpty) return;
        StartPosition = FormStartPosition.Manual;
        Bounds = UiLanguage.PreviousBounds;
        UiLanguage.PreviousBounds = Rectangle.Empty;
        var pages = new[]{home,configuration,sandboxPage,modPage,networkPage,filesPage,adminPage,console};
        if (UiLanguage.PreviousPage >= 0 && UiLanguage.PreviousPage < pages.Length)
            ShowPage(pages[UiLanguage.PreviousPage]);
    }
}


