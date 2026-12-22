using System;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private readonly string databasePath;
        private bool temporary;
        internal ChatHistory SavedHistory => temporary || Busy ? null : historyStore;
        internal bool CanSwitchMode => !Busy;

        internal bool ConfirmDiscard(Window owner)
        {
            return !temporary || (Messages.Children.Count == 1 && Input.Text.Length == 0 && files.Count == 0)
                || MessageBox.Show(owner, L10n.Get("DiscardPrivate"), L10n.Get("PrivateChat"),
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        private void TogglePrivate(object sender, RoutedEventArgs e)
        {
            if (!Busy && ConfirmDiscard(this)) SetPrivate(!temporary);
        }

        private void ResetPrivate(object sender, RoutedEventArgs e)
        {
            if (temporary && !Busy && ConfirmDiscard(this)) ResetView("");
        }

        private void SetPrivate(bool enabled)
        {
            if (Busy || temporary == enabled) return;
            if (enabled)
            {
                if (historyStore != null) RememberDraft();
                CloseHistory();
                Chats.ItemsSource = null;
                ProjectPicker.ItemsSource = null;
                SearchBox.Clear();
                ProjectBar.Visibility = SaveWarning.Visibility = Visibility.Collapsed;
            }
            temporary = enabled;
            PrivateInfo.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            Sidebar.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
            PrivateButton.SetResourceReference(ContentControl.ContentProperty, enabled ? "Ui.ExitPrivate" : "Ui.PrivateChat");
            ResetView("");
            if (!enabled) OpenHistory(databasePath);
            UpdateSidebar();
            ShowState(engine.State);
            Input.Focus();
        }

        internal void AfterCleanup(bool history)
        {
            if (historyStore == null) return;
            if (history)
            {
                drafts.Clear();
                SearchBox.Clear();
                AccessHistory(RestoreChat);
                RefreshChats();
            }
            else if (projectIndex != null && scan == null && !paused)
                StartScan(false, Array.Empty<string>());
        }
    }
}
