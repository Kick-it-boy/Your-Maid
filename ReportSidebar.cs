using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private readonly ReportStore reportStore;
        private ReportPage reportPage;
        private WeeklyReport reportDetail;
        private bool reportBusy;
        private string reportNoticeKey;
        private object[] reportNoticeArgs;

        private static string R(string key) => L10n.Get("R" + key);

        private void Notice(string key, params object[] args)
        {
            reportNoticeKey = key;
            reportNoticeArgs = args;
            ReportNotice.Text = key == null ? "" : string.Format(R(key),args);
            ReportNotice.Visibility = key == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void ImportReport(object sender, RoutedEventArgs e)
        {
            if (reportBusy) return;
            bool demo = (string)((Button)sender).Tag == "demo";
            var picker = new OpenFileDialog {
                Title = R(demo ? "Demo" : "Import"), Filter = "JSON (*.json)|*.json",
                CheckFileExists = true, RestoreDirectory = true
            };
            if (picker.ShowDialog(this) == true)
                await LoadReports(reportPage?.Week,picker.FileName,demo);
        }

        private async void ConfirmClearReports(object sender, RoutedEventArgs e)
        {
            if (!reportBusy && MessageBox.Show(this,R("Confirm"),R("Clear"),MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No) == MessageBoxResult.Yes)
                await LoadReports(reportPage?.Week,clear:true);
        }

        private async void WeekChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!reportBusy && ReportWeek.SelectedItem is string week && week != reportPage?.Week)
                await LoadReports(week);
        }

        private async Task LoadReports(string week, string file = null, bool demo = false, bool clear = false)
        {
            if (reportBusy) return;
            reportBusy = true;
            ReportWorkspace.IsEnabled = false;
            Notice("Loading");
            try
            {
                ImportResult result = null;
                var page = await Task.Run(() => {
                    if (clear) reportStore.ClearDemo();
                    if (file != null) result = reportStore.Import(file,demo);
                    return reportStore.Read(result?.Week ?? week);
                });
                if (reading.IsCancellationRequested) return;
                reportPage = page;
                ReportWeek.ItemsSource = page.Weeks;
                ReportWeek.SelectedItem = page.Week;
                ReportWeek.Visibility = page.Week == null ? Visibility.Collapsed : Visibility.Visible;
                ClearReports.IsEnabled = page.HasDemo;
                if (result?.Error != null) Notice(result.Error);
                else if (result != null) Notice("Imported",result.Added,result.Skipped);
                else Notice(clear ? "Cleared" : null);
                if (result?.Error == null)
                {
                    AllReports.IsChecked = true;
                    ShowOverview();
                }
                RenderRows();
            }
            catch (Exception)
            {
                Notice("Database");
                ReportWeek.SelectedItem = reportPage?.Week;
            }
            finally
            {
                reportBusy = false;
                ReportWorkspace.IsEnabled = true;
            }
        }

        private void RefreshReportLanguage()
        {
            ShowLastSync();
            if (reportNoticeKey != null) Notice(reportNoticeKey,reportNoticeArgs);
            if (reportPage == null) return;
            RenderRows();
            if (reportDetail != null)
            {
                var inputs = DetailLines.Children.OfType<TextBox>().Select(b=>b.Text).ToArray();
                var offset = DetailScroll.VerticalOffset;
                ShowDetail(reportDetail);
                int index = 0;
                foreach (var box in DetailLines.Children.OfType<TextBox>())
                    if (!box.IsReadOnly && index<inputs.Length) box.Text=inputs[index++];
                DetailScroll.ScrollToVerticalOffset(offset);
            }
        }

        private sealed class ReportRow
        {
            internal WeeklyReport Report;
            public string Title => Report.Name + " · " + Report.Id;
            internal string State;
            public string Badge => R(State);
            public string Tone => Report.Status != "ready" ? "#A52443" : Report.Flags.Length == 0 ? "#196854" : "#8E5000";
            public string Caption => Report.Manager + "   ·   v" + Report.Revision + "   ·   " +
                (Report.Errors.Length != 0 ? ErrorText(Report) :
                R("Leads") + " " + Report.Current[1] + "    " + Format(Report.Metrics[3],"%")) +
                (Report.Flags.Length == 0 ? "" : "   ·   " + FlagText(Report));
        }

        private static string FlagText(WeeklyReport r) => string.Join(" · ", r.Flags.Select(f =>
            f == "LEADS_DOWN" || f == "ZERO_LEADS" || f == "NO_BASELINE" ? R(f) : f));

        private static string ErrorText(WeeklyReport r) => string.Join(" · ",r.Errors.Select(code =>
            code == "MISSING_CURRENT" ? R("MissingCurrent") + " (" + code + ")" : code));

        private void FilterReports(object sender, RoutedEventArgs e) => RenderRows();

        private void RenderRows()
        {
            if (reportPage == null) return;
            var rows = reportPage.Rows;
            int ready = rows.Count(r => r.Status == "ready");
            ReportTotals.Text = string.Format(R("Totals"),rows.Count,reportPage.States.Values.Count(v=>v=="pending_review"),rows.Count-ready);
            var visible = rows.Where(r => RiskReports.IsChecked == true ? r.Flags.Length > 0 :
                ErrorReports.IsChecked != true || r.Status != "ready").Select(r => new ReportRow { Report = r, State=reportPage.States[r.Id] }).ToList();
            ReportRows.ItemsSource = visible;
            NoReports.Text = rows.Count == 0 ? R("Empty") : R("NoMatches");
            NoReports.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowOverview()
        {
            reportDetail = null;
            DetailLines.Children.Clear();
            ReportDetails.Visibility = Visibility.Collapsed;
            ReportOverview.Visibility = Visibility.Visible;
        }

        private void BackToReports(object sender, RoutedEventArgs e) => ShowOverview();

        private void OpenReport(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).DataContext is ReportRow row) ShowDetail(row.Report);
        }

        private static string Format(decimal? value, string unit = "") => value.HasValue
            ? (unit == "%" && value > 0 ? "+" : "") + value.Value.ToString("F2",CultureInfo.InvariantCulture) + unit : "N/A";

        private void Line(string text, bool heading = false)
        {
            DetailLines.Children.Add(new TextBlock {
                Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,heading ? 10 : 3,0,2),
                FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = heading ? Brushes.Maroon : Foreground
            });
        }

        private void RawLine(string title, long?[] raw)
        {
            Line(R(title),true);
            if (raw == null) { Line("N/A"); return; }
            Line(R("Spend") + "  " + Format(raw[0]/100m," CAD") + "   ·   " + R("Revenue") + "  " + Format(raw[3]/100m," CAD"));
            Line(R("Leads") + "  " + (raw[1]?.ToString() ?? "N/A") + "   ·   " + R("Closes") + "  " + (raw[2]?.ToString() ?? "N/A"));
        }

        private void ShowDetail(WeeklyReport r)
        {
            ReviewSnapshot review;
            try { review = reportStore.Review(r.Id,reportPage.Week,r.Revision); }
            catch { Notice("Database"); return; }
            reportDetail = r;
            ReportOverview.Visibility = Visibility.Collapsed;
            ReportDetails.Visibility = Visibility.Visible;
            DetailLines.Children.Clear();
            Line(r.Name + " · " + r.Id,true);
            Line(reportPage.Week + "   ·   v" + r.Revision + "   ·   " + r.Manager);
            Line(R(review.State));
            VersionPicker(review);
            if (r.Flags.Length > 0) Line(FlagText(r) + "  (" + string.Join(", ",r.Flags) + ")");
            if (r.Errors.Length > 0) Line(R("Errors") + "  " + ErrorText(r));
            Line("KPI",true);
            Line("CPL   " + Format(r.Metrics[0]/100m," CAD") + "   ·   ROAS   " + Format(r.Metrics[2]));
            Line(R("Rate") + "   " + (r.Metrics[1].HasValue ? Format(r.Metrics[1]) + "%" : "N/A"));
            Line(R("Change") + "   " + Format(r.Metrics[3],"%"));
            RawLine("Current",r.Current);
            RawLine("Previous",r.Previous);
            if (r.Status == "ready")
            {
                Line(R("Draft"),true);
                Line(r.Summary);
                foreach (var observation in r.Observations) Line("• " + observation);
                Line(R("Action"),true);
                Line(r.Action);
                ReviewPanel(review);
            }
            DetailScroll.ScrollToTop();
        }
    }
}
