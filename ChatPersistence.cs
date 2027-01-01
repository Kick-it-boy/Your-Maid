using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private const int PageSize = 30;
        private ChatHistory historyStore;
        private long oldest = long.MaxValue;
        private long activeReply;
        private TextBlock activeQuestion;
        private string partialAnswer, checkpoint;
        private readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        private string DisplayQuestion(string text) => files.Count == 0 ? text :
            string.Join("、", files.Keys.Select(Path.GetFileName)) + "\n" + text;

        private static string WithNote(string text, string note) =>
            string.IsNullOrEmpty(text) ? note : text + "\n\n" + note;

        private void AccessHistory(Action operation)
        {
            try { operation(); }
            catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException ||
                ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException ||
                ex is TypeInitializationException || ex is DllNotFoundException)
            {
                saveTimer.Stop();
                ReleaseIndex();
                historyStore?.Dispose();
                historyStore = null;
                UpdateSidebar();
                SaveWarning.Visibility = Visibility.Visible;
            }
        }

        private void ConfigureHistory()
        {
            saveTimer.Tick += (s, e) =>
            {
                if (partialAnswer == checkpoint) return;
                SaveReply("pending", partialAnswer);
                checkpoint = partialAnswer;
            };
            Loaded += (s, e) => History.ScrollToEnd();
        }

        private void OpenHistory(string path)
        {
            AccessHistory(() =>
            {
                historyStore = new ChatHistory(path);
                RefreshProjects();
                RestoreChat();
                RefreshChats();
            });
        }

        private void ReadPage()
        {
            bool latest = oldest == long.MaxValue;
            var page = historyStore.Read(oldest, PageSize + 1);
            Older.Visibility = page.Count > PageSize ? Visibility.Visible : Visibility.Collapsed;
            int at = 1; // Keep the localized welcome above the history.
            foreach (var item in page.Skip(Math.Max(0, page.Count - PageSize)))
            {
                oldest = Math.Min(oldest, item.Id);
                AddMessage(item.Display, true, at++);
                string answer = item.Answer;
                switch (item.State)
                {
                    case "no_sources": answer = L10n.Get("SearchAdvice"); break;
                    case "pending":
                    case "interrupted": answer = WithNote(answer, L10n.Get("Interrupted")); break;
                    case "stopped": answer = WithNote(answer, L10n.Get("Stopped")); break;
                    case "timeout": answer = WithNote(answer, L10n.Get("Timeout")); break;
                }
                var evidence = Decode(item.Evidence);
                if (evidence?.WebUrls != null)
                {
                    RestoreWebReply(AddMessage(answer,false,at++),answer,evidence,
                        latest && item.State == "complete",item.Question);
                    continue;
                }
                var restored=AddMessage(answer, false, at++);
                if (item.State=="complete") ChatMarkdown.Display(restored,answer);
                ShowEvidence(restored, evidence);
                if (latest && (item.State == "complete" || item.State == "no_sources"))
                    recentSources = evidence != null && !evidence.Manual ? evidence.Names : Array.Empty<string>();
            }
        }

        private void LoadOlder(object sender, RoutedEventArgs e)
        {
            if (historyStore == null) return;
            double fromBottom = History.ExtentHeight - History.VerticalOffset;
            AccessHistory(ReadPage);
            History.UpdateLayout();
            History.ScrollToVerticalOffset(History.ExtentHeight - fromBottom);
        }

        private void BeginReply(string question, TextBlock display)
        {
            activeEvidence = null;
            activeQuestion = display;
            checkpoint = partialAnswer = "";
            if (temporary || historyStore == null) return;
            drafts.Remove(DraftKey);
            AccessHistory(() => activeReply = historyStore.Begin(question, display.Text, files.Count > 0));
            if (activeReply != 0) { saveTimer.Start(); RefreshChats(); }
        }

        private void SaveReply(string state, string answer)
        {
            if (activeReply != 0 && historyStore != null)
                AccessHistory(() => historyStore.SaveWithEvidence(activeReply, activeQuestion.Text, answer, state, string.IsNullOrEmpty(answer) ? null : activeEvidence));
        }

        private void FinishReply(string state, string answer)
        {
            saveTimer.Stop();
            SaveReply(state, answer);
            activeReply = 0;
            activeQuestion = null;
        }

        private void CloseHistory()
        {
            search?.Cancel();
            FinishReply(generation?.IsCancellationRequested == true ? "stopped" : "interrupted", partialAnswer);
            ReleaseIndex();
            historyStore?.Dispose();
            historyStore = null;
        }
    }
}
