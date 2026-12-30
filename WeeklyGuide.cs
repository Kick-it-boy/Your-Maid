using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Windows;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private static string WeeklyGuideName(AppLanguage choice, CultureInfo culture)
        {
            string code;
            switch (L10n.Resolve(choice, culture))
            {
                case AppLanguage.Chinese: code = "zh"; break;
                case AppLanguage.Japanese: code = "ja"; break;
                case AppLanguage.Spanish: code = "es"; break;
                case AppLanguage.French: code = "fr"; break;
                default: code = "en"; break;
            }
            return "weekly-" + code + ".pdf";
        }

        internal static string ExtractWeeklyGuide(AppLanguage choice, CultureInfo culture)
        {
            var assembly = typeof(ChatWindow).Assembly;
            string name = WeeklyGuideName(choice,culture);
            string folder = Path.Combine(Path.GetTempPath(), "Your-Maid", assembly.ManifestModule.ModuleVersionId.ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder,name);
            using (var input = assembly.GetManifestResourceStream("Guides." + name))
            {
                if (input == null) throw new FileNotFoundException();
                if (File.Exists(file))
                {
                    using (var existing = File.OpenRead(file))
                    using (var hash = System.Security.Cryptography.SHA256.Create())
                    {
                        if (Convert.ToBase64String(hash.ComputeHash(input)) == Convert.ToBase64String(hash.ComputeHash(existing)))
                            return file;
                        input.Position = 0;
                    }
                }
                string temp = Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                try
                {
                    using (var output = new FileStream(temp, FileMode.CreateNew,FileAccess.Write)) input.CopyTo(output);
                    if (File.Exists(file)) File.Replace(temp,file,null);
                    else File.Move(temp,file);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            return file;
        }

        internal static void WriteWeeklyKit(string destination, AppLanguage choice, CultureInfo culture)
        {
            if (!Path.IsPathRooted(destination) || !string.Equals(Path.GetExtension(destination),".zip",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(nameof(destination));
            string temp = Path.Combine(Path.GetDirectoryName(destination),Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using (var output = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using (var zip = new ZipArchive(output,ZipArchiveMode.Create))
                {
                    foreach (string name in new[] { "Clients.csv", "Performance.csv", "measurements.csv",
                        "Your-Maid-Weekly-03.json", "Your-Maid-Weekly-04-Mock.json", "Your-Maid-Weekly-04.json",
                        "Your-Maid-Weekly-05.json", "start-local-model.ps1", "Guide.pdf" })
                    {
                        string resource = name=="Guide.pdf" ? "Guides."+WeeklyGuideName(choice,culture) : "WeeklyKit."+name;
                        using (var input = typeof(ChatWindow).Assembly.GetManifestResourceStream(resource))
                        {
                            if (input==null) throw new FileNotFoundException(resource);
                            using (var entry = zip.CreateEntry(name,CompressionLevel.Optimal).Open()) input.CopyTo(entry);
                        }
                    }
                }
                File.Move(temp,destination);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private void ExportWeeklyKit(object sender, RoutedEventArgs e)
        {
            var picker = new Microsoft.Win32.SaveFileDialog { Title=R("Kit"), FileName="Your-Maid-Weekly-Lab.zip",
                Filter="ZIP (*.zip)|*.zip", DefaultExt=".zip", OverwritePrompt=false };
            try
            {
                if (picker.ShowDialog(this)!=true) return;
                if (File.Exists(picker.FileName)) { Notice("Exists"); return; }
                WriteWeeklyKit(picker.FileName,Preferences.Language,CultureInfo.CurrentUICulture);
                Notice("KitSaved");
            }
            catch { Notice("WriteFailed"); }
        }

        private void OpenWeeklyGuide(object sender, RoutedEventArgs e)
        {
            try
            {
                var file = ExtractWeeklyGuide(Preferences.Language,CultureInfo.CurrentUICulture);
                Process.Start(new ProcessStartInfo(file) { UseShellExecute=true })?.Dispose();
            }
            catch { Notice("GuideError"); }
        }
    }
}
