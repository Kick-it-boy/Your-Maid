using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    public partial class SettingsWindow : Window
    {
        public SettingsWindow()
        {
            InitializeComponent();
            AutoUpdates.IsChecked = Preferences.AutoUpdates;
            MaxHeight = SystemParameters.WorkArea.Height;
            VersionLabel.Text = string.Format(L10n.Get("InstalledVersion"), Updates.UpdateManager.Current);
            PrivateDefault.IsChecked = Preferences.StartPrivate;
            CacheEnabled.IsChecked = Preferences.CacheText;
            Loaded += (s,e) =>
            {
                store = Chat?.SavedHistory;
                PrivateDefault.IsEnabled = Chat?.CanSwitchMode == true;
                DataPanel.Visibility = store == null ? Visibility.Collapsed : Visibility.Visible;
                if (store == null) Feedback.Text = L10n.Get("StorageUnavailable");
                else if (store.Current == 0) Scope.SelectedIndex = 1;
            };
            Tabs.SelectionChanged += (s,e) =>
            {
                if (e.OriginalSource == Tabs && PrivacyTab.IsSelected && store != null) RunStorage(() => Task.CompletedTask);
            };
            Closing += (s,e) => e.Cancel = working;
            LanguageChoice.SelectedIndex = (int)Preferences.Language;
            SizeChoice.SelectedIndex = (int)Preferences.Size;
            Large.IsChecked = Preferences.LargeText;
            Eco.IsChecked = Preferences.Mode == Performance.Eco;
            Balanced.IsChecked = Preferences.Mode == Performance.Balanced;
            High.IsChecked = Preferences.Mode == Performance.High;
        }

        private ChatWindow Chat => Owner as ChatWindow;
        private ChatHistory store;
        private bool working;

        private async void RunStorage(Func<Task> action, string success = null, bool clear = false)
        {
            if (working || store == null) return;
            working = true;
            IsEnabled = false;
            Feedback.Text = L10n.Get("Working");
            try
            {
                await action();
                var usage = await Task.Run(() => store.Measure(clear));
                if (clear) Chat.AfterCleanup(false);
                UsageLabel.Text = string.Format(L10n.Get("Usage"),
                    usage.Chats, usage.Messages, usage.Database / 1048576.0,
                    usage.Indexes / 1048576.0, usage.Cached / 1048576.0);
                Feedback.Text = success == null ? "" : L10n.Get(success);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is Microsoft.Data.Sqlite.SqliteException || ex is InvalidOperationException ||
                ex is ArgumentException || ex is NotSupportedException)
            {
                Feedback.Text = ex.Message == L10n.Get("NothingExport") ? ex.Message : L10n.Get("StorageError");
            }
            finally { working = false; IsEnabled = true; }
        }

        private void ExportHistory(object sender, RoutedEventArgs e)
        {
            var scope = (ChatHistory.ExportScope)Scope.SelectedIndex;
            if (scope == ChatHistory.ExportScope.Current && store.Current == 0)
            {
                Feedback.Text = L10n.Get("NothingExport");
                return;
            }
            var dialog = new SaveFileDialog {
                Title = L10n.Get("ExportLabel"), Filter = "TXT (*.txt)|*.txt|JSON (*.json)|*.json",
                FileName = "Your-Maid-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                AddExtension = true, OverwritePrompt = true, RestoreDirectory = true
            };
            if (dialog.ShowDialog(this) != true) return;
            string path = dialog.FileName;
            bool json = dialog.FilterIndex == 2;
            RunStorage(() => Task.Run(() => store.Export(path, scope, json)), "ExportDone");
        }

        private bool Confirm(string key) => MessageBox.Show(this, L10n.Get(key), L10n.Get("PrivacyTab"),
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

        private void PurgeCache(object sender, RoutedEventArgs e)
        {
            if (Confirm("ConfirmCache")) RunStorage(() => Task.CompletedTask, "CleanDone", true);
        }

        private void PurgeHistory(object sender, RoutedEventArgs e)
        {
            if (!Confirm("ConfirmHistory")) return;
            RunStorage(async () =>
            {
                store.EraseHistory();
                Chat.AfterCleanup(true);
                await Task.Run(() => store.Compact());
            }, "CleanDone");
        }

        private void PreviewGreeting(object sender, SelectionChangedEventArgs e)
        {
            Sample.Text = L10n.Get("Pet", (AppLanguage)LanguageChoice.SelectedIndex);
        }

        private void CheckUpdates(object sender, RoutedEventArgs e) => Updates.UpdateWindow.Open(this);

        private void Save(object sender, RoutedEventArgs e)
        {
            var previous = Preferences.AutoUpdates;
            var mode = Eco.IsChecked == true ? Performance.Eco :
                High.IsChecked == true ? Performance.High : Performance.Balanced;
            try
            {
                if (working) return;
                if (Preferences.StartPrivate && PrivateDefault.IsChecked != true && !Chat.ConfirmDiscard(this)) return;
                Preferences.AutoUpdates = AutoUpdates.IsChecked == true;
                Preferences.Save(mode, (AppLanguage)LanguageChoice.SelectedIndex, Large.IsChecked == true,
                    PrivateDefault.IsChecked == true, CacheEnabled.IsChecked == true, (PetSize)SizeChoice.SelectedIndex);
                DialogResult = true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Preferences.AutoUpdates = previous;
                MessageBox.Show(this, L10n.Get("SaveError"), L10n.Get("SettingsTitle"));
            }
        }
    }
}
