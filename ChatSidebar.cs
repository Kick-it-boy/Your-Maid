using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private CancellationTokenSource search;
        private readonly Dictionary<long, string> drafts = new Dictionary<long, string>();
        private bool Busy => generation != null || importing;

        private void UpdateSidebar()
        {
            RefreshWebControls();
            PrivateButton.IsEnabled = PrivateInfo.IsEnabled = !Busy;
            ManageMcp.IsEnabled = ManageSkills.IsEnabled = SkillTag.IsEnabled = SkillMenu.IsEnabled = !Busy;
            Sidebar.IsEnabled = historyStore != null && !Busy;
            AutoSearch.IsEnabled = EditProjectButton.IsEnabled = FilesButton.IsEnabled = Sidebar.IsEnabled;
            Sidebar.ToolTip = Busy ? L10n.Get("ChatBusy") : null;
            ToolTipService.SetShowOnDisabled(Sidebar, true);
        }

        private void SearchChanged(object sender, TextChangedEventArgs e)
        {
            if (ClearSearch == null) return;
            SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            ClearSearch.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            RefreshChats();
        }

        private void ClearQuery(object sender, RoutedEventArgs e)
        {
            SearchBox.Clear();
            SearchBox.Focus();
        }

        private void SearchKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) ClearQuery(sender, e);
            else if (e.Key != Key.Enter && e.Key != Key.Return) return;
            e.Handled = true; // Enter in the search field must not send a draft.
        }

        private async void RefreshChats()
        {
            search?.Cancel();
            var store = historyStore;
            if (store == null) return;
            string query = SearchBox.Text.Trim();
            using (var request = new CancellationTokenSource())
            {
                search = request;
                try
                {
                    List<ChatHistory.Entry> results = null;
                    if (query.Length == 0) AccessHistory(() => results = store.ListChats());
                    else
                    {
                        await Task.Delay(220, request.Token);
                        results = await Task.Run(() => store.Search(query, request.Token), request.Token);
                    }
                    if (request.IsCancellationRequested || results == null || historyStore != store) return;
                    Chats.ItemsSource = results;
                    EmptyList.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    EmptyList.SetResourceReference(TextBlock.TextProperty, query.Length == 0 ? "Ui.NoChats" : "Ui.NoResults");
                }
                catch (OperationCanceledException) when (request.IsCancellationRequested) { }
                catch (Microsoft.Data.Sqlite.SqliteException)
                {
                    if (!request.IsCancellationRequested) Status(L10n.Get("SearchFailed"));
                }
                finally { if (search == request) search = null; }
            }
        }

        private void NewChat(object sender, RoutedEventArgs e)
        {
            if (Busy || historyStore == null) return;
            SearchBox.Clear();
            if (historyStore.Current != 0) SwitchChat(0);
            Input.Focus();
        }

        private void ChooseChat(object sender, RoutedEventArgs e) =>
            SwitchChat(((ChatHistory.Entry)((Button)sender).DataContext).Id);

        private void SwitchChat(long id)
        {
            if (Busy || historyStore == null || historyStore.Current == id) return;
            AccessHistory(() =>
            {
                RememberDraft();
                historyStore.Select(id);
                RestoreChat();
                RefreshChats();
            });
        }

        private void RestoreChat()
        {
            ResetView(drafts.TryGetValue(DraftKey, out var draft) ? draft : "");
            ReadPage();
            foreach (var item in historyStore.Read(long.MaxValue, 6, true))
            {
                if (Decode(item.Evidence)?.WebUrls != null) continue;
                turns.Add(new { role = "user", content = item.Question });
                turns.Add(new { role = "assistant", content = item.Answer });
            }
            History.ScrollToEnd();
        }

        private void ResetView(string input)
        {
            WebSearch.Reset(temporary);
            ResetWebControls();
            SelectSkill(null);
            Older.Visibility = Visibility.Collapsed;
            partialAnswer = checkpoint = activeEvidence = "";
            recentSources = Array.Empty<string>();
            oldest = long.MaxValue;
            previous = "";
            files.Clear();
            Attachments.Children.Clear();
            Hint.Text = L10n.Get("Hint");
            Status("");
            // Discard undo history when changing chats, including two blank drafts.
            Input.IsUndoEnabled = false;
            Input.Text = input;
            Input.IsUndoEnabled = true;
            Input.CaretIndex = Input.Text.Length;
            Messages.Children.RemoveRange(1, Messages.Children.Count - 1);
            turns.Clear();
            turns.Add(SystemMessage());
        }

        private void RowMenu(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            ChatOptions(sender, e);
        }

        private void ChatOptions(object sender, RoutedEventArgs e)
        {
            var source = (FrameworkElement)sender;
            var entry = (ChatHistory.Entry)source.DataContext;
            var rename = new MenuItem { Header = L10n.Get("RenameChat") };
            var delete = new MenuItem { Header = L10n.Get("DeleteChat"), Foreground = Brushes.Firebrick };
            rename.Click += (s, args) => EditChat(entry, false);
            delete.Click += (s, args) => EditChat(entry, true);
            var popup = new ContextMenu { PlacementTarget = source, FontSize = 16, Items = { rename, delete } };
            popup.IsOpen = true;
        }

        private void EditChat(ChatHistory.Entry entry, bool deleting)
        {
            if (Busy || historyStore == null) return;
            var box = new TextBox { Text = entry.Title, MaxLength = 100, Padding = new Thickness(8) };
            var dialog = new Window {
                Owner = this, Title = L10n.Get(deleting ? "DeleteChat" : "RenameChat"),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Width = 420,
                SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                Background = Brushes.LavenderBlush, FontFamily = FontFamily, FontSize = 16,
                ShowInTaskbar = false
            };
            var cancel = new Button { Content = L10n.Get("Cancel"), IsCancel = true,
                Background = Brushes.White, Foreground = Foreground, Margin = new Thickness(0,0,10,0) };
            var ok = new Button { Content = L10n.Get(deleting ? "DeleteChat" : "Save"),
                IsDefault = !deleting, Background = deleting ? Brushes.Firebrick : Send.Background };
            cancel.Style = ok.Style = (Style)FindResource(typeof(Button));
            ok.Click += (s, e) => dialog.DialogResult = true;
            box.TextChanged += (s, e) => ok.IsEnabled = !string.IsNullOrWhiteSpace(box.Text);
            var panel = new StackPanel { Margin = new Thickness(22) };
            if (deleting)
                panel.Children.Add(new TextBlock { Text = L10n.Get("ConfirmDelete") + "\n\n" + entry.Title,
                    TextWrapping = TextWrapping.Wrap, MaxHeight = 190 });
            else panel.Children.Add(box);
            panel.Children.Add(new StackPanel { HorizontalAlignment = HorizontalAlignment.Right,
                Orientation = Orientation.Horizontal, Margin = new Thickness(0,20,0,0), Children = {cancel,ok} });
            dialog.Content = panel;
            dialog.Loaded += (s, e) => { if (deleting) cancel.Focus(); else { box.Focus(); box.SelectAll(); } };
            if (dialog.ShowDialog() == true) ChangeChat(entry.Id, deleting ? null : box.Text);
        }

        private void ChangeChat(long id, string title)
        {
            if (Busy || historyStore == null) return;
            AccessHistory(() =>
            {
                if (title != null) historyStore.Rename(id, title);
                else
                {
                    bool current = historyStore.Current == id;
                    historyStore.Delete(id);
                    drafts.Remove(id);
                    if (current) RestoreChat();
                }
                RefreshChats();
            });
        }
    }
}
