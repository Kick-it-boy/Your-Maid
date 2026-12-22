using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        internal bool MayRestart(Window owner)
        {
            if (Busy) {
                MessageBox.Show(owner, L10n.Get("UpdateBusy"), L10n.Get("UpdateTitle"));
                return false;
            }
            if (!ConfirmDiscard(owner)) return false;
            return (temporary || (Input.Text.Length == 0 && files.Count == 0 && drafts.Count == 0)) ||
                MessageBox.Show(owner,L10n.Get("UpdateDraft"),L10n.Get("UpdateTitle"),
                    MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No) == MessageBoxResult.Yes;
        }
    }
}

namespace Your_Maid.Updates
{
    internal static class UpdateLaunch
    {
        private const string Helper = "Your-Maid.Updater.exe";

        internal static bool RecoverBeforeStartup()
        {
            if (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".maid-pending"))) return false;
            var args = Environment.GetCommandLineArgs();
            if (args.Length == 3 && args[1] == "--update-start" && Guid.TryParseExact(args[2],"N",out _)) {
                if (EventWaitHandle.TryOpenExisting("YourMaid.Started." + args[2],out var ready)) {
                    ready.Dispose();
                    return false;
                }
            }
            try {
                Start("recover",(int)L10n.Resolve(Preferences.Language,CultureInfo.CurrentUICulture)-1);
            } catch {
                MessageBox.Show(L10n.Get("UpdateRecoveryError"),"Your-Maid");
            }
            return true;
        }

        internal static void ConfirmStartup(Window pet)
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Length != 3 || args[1] != "--update-start" || !Guid.TryParseExact(args[2],"N",out _)) return;
            pet.ContentRendered += (s,e) => {
                try {
                    using (var signal = EventWaitHandle.OpenExisting("YourMaid.Started." + args[2])) signal.Set();
                }
                catch (WaitHandleCannotBeOpenedException) { }
                catch (UnauthorizedAccessException) { }
            };
        }

        internal static async Task<bool> Begin(Window owner, ReleaseIndex release)
        {
            var app = Application.Current;
            var windows = app.Windows.Cast<Window>().Where(w=>w.IsEnabled).ToArray();
            if (app.Windows.OfType<SettingsWindow>().Any(w => w != owner.Owner) ||
                app.Windows.OfType<ChatWindow>().Any(w => !w.MayRestart(owner))) return false;
            int language = (int)L10n.Resolve(Preferences.Language,CultureInfo.CurrentUICulture)-1;
            foreach (var window in windows) window.IsEnabled = false;
            try {
                await Task.Run(() => Start(release.ManifestHash, language));
                app.Shutdown();
                return true;
            }
            catch {
                foreach (var window in windows) window.IsEnabled = true;
                throw;
            }
        }

        private static void Start(string hash, int language)
        {
            var root = AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.Combine(root,Helper);
            string id = Guid.NewGuid().ToString("N");
            string temp = path + "." + id;
            try {
                using (var input = typeof(UpdateLaunch).Assembly.GetManifestResourceStream(Helper))
                using (var output = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    input.CopyTo(output);
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }

            using (var ready = new EventWaitHandle(false,EventResetMode.ManualReset,"YourMaid.Prepared." + id))
            using (var self = Process.GetCurrentProcess())
            using (var child = Process.Start(new ProcessStartInfo(path,
                self.Id + " " + id + " " + hash + " " + language) {
                UseShellExecute = false, WorkingDirectory = root
            }))
            {
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed < TimeSpan.FromSeconds(20)) {
                    if (ready.WaitOne(100)) return;
                    if (child.HasExited) break;
                }
                throw new IOException();
            }
        }
    }
}
