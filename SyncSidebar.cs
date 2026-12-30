using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private SyncSettings sync;
        private string syncFile, syncStatusKey;
        private CancellationTokenSource syncCancel;

        private void InitSync()
        {
            syncFile = Path.GetFullPath(databasePath) + ".weekly.dat";
            try { sync = SyncSettings.Load(syncFile); }
            catch { sync = new SyncSettings(); SyncMessage("Config"); }
            SyncEnabled.IsChecked = sync.Address != null;
            SyncAddress.Text = sync.Address ?? "";
            SyncSecret.Password = sync.Key ?? "";
            DateTime today;
            try { today = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow,"Eastern Standard Time").Date; }
            catch (TimeZoneNotFoundException) { return; }
            catch (InvalidTimeZoneException) { return; }
            SyncWeek.Text = today.AddDays(-7 - ((int)today.DayOfWeek+6)%7).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            ShowLastSync();
        }

        private void SyncAddressChanged(object sender, TextChangedEventArgs e)
        {
            SyncSecret?.Clear();
            if (sync != null && SyncStatus != null) SyncMessage(null);
        }

        private void SyncMessage(string key)
        {
            syncStatusKey = key;
            SyncStatus.Text = key == null ? "" : R(key);
        }

        private void ShowLastSync()
        {
            if (sync == null) return;
            SyncMessage(syncStatusKey);
            SyncLast.Text = sync.Last == null ? "" : R("LastSync") + " " + sync.Last + " · " +
                string.Format(R(sync.Result),sync.Added,sync.Skipped);
        }

        private void SaveSync(object sender, RoutedEventArgs e)
        {
            try
            {
                if (SyncEnabled.IsChecked != true)
                {
                    File.Delete(syncFile);
                    sync = new SyncSettings();
                    SyncAddress.Clear();
                    SyncSecret.Clear();
                }
                else
                {
                    var next = new SyncSettings { Address=SyncAddress.Text.Trim(), Key=SyncSecret.Password };
                    next.Endpoint();
                    if (next.Address == sync.Address)
                    {
                        next.Last = sync.Last; next.Result = sync.Result;
                        next.Added = sync.Added; next.Skipped = sync.Skipped;
                    }
                    next.Save(syncFile);
                    sync = next;
                }
                SyncMessage("SavedSync");
                ShowLastSync();
            }
            catch { SyncMessage("Config"); }
        }

        private void CancelSync(object sender, RoutedEventArgs e) => syncCancel?.Cancel();

        private async void RunSync(object sender, RoutedEventArgs e)
        {
            if (reportBusy || syncCancel != null) return;
            if (SyncEnabled.IsChecked != true || sync.Address != SyncAddress.Text.Trim() || sync.Key != SyncSecret.Password)
            { SyncMessage("Config"); return; }
            bool probe = sender == ProbeButton;
            string week = SyncWeek.Text;
            reportBusy = true;
            SyncFields.IsEnabled = ReportWorkspace.IsEnabled = false;
            StopSync.Visibility = Visibility.Visible;
            SyncMessage("Loading");
            syncCancel = CancellationTokenSource.CreateLinkedTokenSource(reading.Token);
            string status;
            ImportResult result = null;
            try
            {
                var token = syncCancel.Token;
                var batch = await Task.Run(() => ReportSync.Fetch(sync,week,token));
                token.ThrowIfCancellationRequested();
                StopSync.Visibility = Visibility.Collapsed;
                status = "ProbeOk";
                if (!probe)
                {
                    result = await Task.Run(() => reportStore.ImportRemote(batch));
                    status = result.Error ?? "Imported";
                }
            }
            catch (InvalidDataException ex) { status = ex.Message; }
            catch (Exception) { status = StopSync.Visibility == Visibility.Visible ? "Network" : "Database"; }
            finally
            {
                reportBusy = false;
                SyncFields.IsEnabled = ReportWorkspace.IsEnabled = true;
                StopSync.Visibility = Visibility.Collapsed;
            }
            if (syncCancel.IsCancellationRequested && result == null) status = "Cancelled";
            syncCancel.Dispose();
            syncCancel = null;
            if (reading.IsCancellationRequested) return;
            SyncMessage(probe ? status : null);
            if (!probe)
            {
                sync.Last = DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " · " + week;
                sync.Result = status;
                sync.Added = result?.Added ?? 0;
                sync.Skipped = result?.Skipped ?? 0;
                try { sync.Save(syncFile); } catch { SyncMessage("Config"); }
                ShowLastSync();
                if (status == "Imported") await LoadReports(week);
            }
        }
    }
}
