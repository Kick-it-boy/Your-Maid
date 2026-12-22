using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Your_Maid.Updates
{
    public partial class UpdateWindow : Window
    {
        private static UpdateWindow active;
        private static readonly string Stamp = Path.Combine(Path.GetDirectoryName(Preferences.FileName), "update-check.txt");
        private static readonly TimeSpan Day = TimeSpan.FromDays(1);
        private static DateTime last;
        private readonly UpdateService service = new UpdateService();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private UpdatePlan plan;
        private bool busy, restarting;

        private static bool Due(DateTime previous, DateTime now) =>
            previous > now || now - previous >= Day;

        internal static void Schedule()
        {
            try {
                if (File.Exists(Stamp)) last = File.GetLastWriteTimeUtc(Stamp);
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
            timer.Tick += (s,e) => {
                timer.Interval = TimeSpan.FromMinutes(15);
                var now = DateTime.UtcNow;
                if (Preferences.AutoUpdates && active == null && Application.Current.MainWindow?.IsEnabled == true &&
                    Due(last, now))
                    Open(null);
            };
            timer.Start();
        }

        private static void Remember()
        {
            last = DateTime.UtcNow;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Stamp));
                File.WriteAllText(Stamp, last.ToString("O"));
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        internal static void Open(Window owner)
        {
            if (active != null) {
                if (active.IsVisible) {
                    if (active.IsEnabled) {
                        active.WindowState = WindowState.Normal;
                        active.Activate();
                        return;
                    }
                    if (active.busy) {
                        MessageBox.Show(owner, L10n.Get("UpdateDownloading"), L10n.Get("UpdateTitle"));
                        return;
                    }
                }
                active?.Close();
            }
            var window = active = new UpdateWindow();
            if (owner == null) {
                window.ShowActivated = false;
                window.Check(true);
            } else {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                window.Loaded += (s,e) => window.Check(false);
                window.ShowDialog();
            }
        }

        internal UpdateWindow()
        {
            InitializeComponent();
            Closing += (s,e) => e.Cancel = restarting && !Application.Current.Dispatcher.HasShutdownStarted;
            MaxHeight = SystemParameters.WorkArea.Height;
            MaxWidth = SystemParameters.WorkArea.Width;
            if (Preferences.LargeText) FontSize = 19;
            Closed += (s,e) => {
                stop.Cancel();
                if (active == this) active = null;
            };
        }

        private async void Check(bool background)
        {
            Remember();
            try {
                var result = await Task.Run(() => service.Check(stop.Token));
                if (stop.IsCancellationRequested) return;
                if (background && (!Preferences.AutoUpdates ||
                    (result.Status != UpdateStatus.Available && result.Status != UpdateStatus.FullInstaller))) {
                    Close();
                    return;
                }
                Render(result);
                if (background) Show();
            }
            catch (InvalidDataException) {
                if (stop.IsCancellationRequested) return;
                if (background) Close();
                else Finish("UpdateInvalid");
            }
            catch (Exception) {
                if (stop.IsCancellationRequested) return;
                if (background) Close();
                else Finish("UpdateOffline");
            }
        }

        private void Finish(string key)
        {
            Meter.Visibility = ActionButton.Visibility = Visibility.Collapsed;
            Dismiss.Content = L10n.Get("UpdateClose");
            Headline.Text = L10n.Get(key);
        }

        internal void Render(UpdatePlan result)
        {
            plan = result;
            bool full = plan.Status == UpdateStatus.FullInstaller;
            if (!full && plan.Status != UpdateStatus.Available) {
                Finish("UpdateTitle");
                Status.Text = plan.Message(Preferences.Language);
                return;
            }
            Meter.Visibility = Visibility.Collapsed;
            Details.Visibility = ActionButton.Visibility = Visibility.Visible;
            Headline.Text = L10n.Get("UpdateFound");
            Versions.Text = UpdateManager.Current + "   →   " + plan.Release.Version;
            Notes.Text = plan.Release.Notes(Preferences.Language);
            Estimate.Text = full ? L10n.Get("UpdateFullSize") :
                string.Format(L10n.Get("UpdateEstimate"), SizeText(plan.DownloadBytes));
            Status.Text = full ? L10n.Get("UpdateFullHint") : L10n.Get("UpdateStageHint") + "\n" + L10n.Get("UpdateResume");
            Dismiss.Content = L10n.Get("UpdateLater");
            ActionButton.Content = L10n.Get(full ? "UpdatePage" : "UpdateNow");
        }

        private static string SizeText(long bytes)
        {
            int unit = 0;
            double value = bytes;
            while (value >= 1024 && unit < 4) { value /= 1024; unit++; }
            return value.ToString("0.##") + " " + new[] { "B", "KiB", "MiB", "GiB", "TiB" }[unit];
        }

        private void Later(object sender, RoutedEventArgs e)
        {
            if (!busy && plan?.Release != null) Remember();
            Close();
        }

        private async void Start(object sender, RoutedEventArgs e)
        {
            if (busy || plan == null) return;
            if (plan.Release.ExpiresUtc <= DateTimeOffset.UtcNow) {
                Finish("UpdateExpired");
                Status.Text = "";
                return;
            }
            try {
                if (plan.Status == UpdateStatus.FullInstaller) {
                    Process.Start(new ProcessStartInfo("https://github.com/Kick-it-boy/Your-Maid/releases/tag/v" +
                        plan.Release.Version) { UseShellExecute = true });
                    Close();
                    return;
                }
                busy = true;
                ActionButton.Visibility = Visibility.Collapsed;
                Dismiss.Content = L10n.Get("UpdatePause");
                Meter.IsIndeterminate = false;
                Meter.Visibility = Visibility.Visible;
                Meter.Value = 0;
                Headline.Text = L10n.Get("UpdateDownloading");
                var progress = new Progress<int>(n => Meter.Value = n);
                await Task.Run(() => service.Stage(plan, progress, stop.Token));
                if (stop.IsCancellationRequested) return;
                restarting = true;
                Headline.Text = L10n.Get("UpdateRestart");
                if (!await UpdateLaunch.Begin(this, plan.Release)) {
                    Render(plan);
                    Status.Text = L10n.Get("UpdateDeferred");
                }
            }
            catch (Exception) {
                if (stop.IsCancellationRequested) return;
                Render(plan);
                Status.Text = L10n.Get("UpdateFailed") + (plan.Status == UpdateStatus.Available ? "\n" + L10n.Get("UpdateResume") : "");
            }
            finally { busy = restarting = false; }
        }
    }
}
