using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private readonly Dictionary<string, string> files =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly CancellationTokenSource reading = new CancellationTokenSource();
        private string previous = "";
        private bool importing;

        private void PickFiles(object sender, RoutedEventArgs e)
        {
            if (importing || generation != null) { Status(L10n.Get("Busy")); return; }
            var dialog = new OpenFileDialog
            {
                Title = L10n.Get("Add"), Multiselect = true,
                Filter = L10n.Get("Supported") + "|*.docx;*.doc;*.xlsx;*.xls;*.xlsm;*.xlsb;*.pdf;*.txt;*.csv;*.tsv;*.md|" + L10n.Get("All") + "|*.*"
            };
            var folder = historyStore?.ActiveProject.Folder;
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                dialog.InitialDirectory = folder;
                dialog.RestoreDirectory = true;
            }
            if (dialog.ShowDialog(this) == true) _ = ImportAsync(dialog.FileNames);
        }

        private void DragFiles(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            e.Effects = importing || generation != null ? DragDropEffects.None : DragDropEffects.Copy;
        }

        private void DropFiles(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled = true;
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) _ = ImportAsync(paths);
        }

        private void Status(string message)
        {
            FileStatus.Text = message;
            FileStatus.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task ImportAsync(string[] paths)
        {
            if (importing || generation != null) return;
            importing = true;
            UpdateSidebar();
            Send.IsEnabled = false;
            var errors = new List<string>();
            try
            {
                foreach (string path in paths)
                {
                    if (files.Count >= 5) { errors.Add(L10n.Get("Limit")); break; }
                    var name = Path.GetFileName(path);
                    if (files.ContainsKey(path)) { errors.Add(name + " · " + L10n.Get("Duplicate")); continue; }
                    Status(L10n.Get("Reading") + " " + name);
                    try
                    {
                        var index = projectIndex;
                        var content = await Task.Run(() => index == null ? DocumentReader.Read(path, reading.Token)
                            : index.Read(path, reading.Token), reading.Token);
                        if (reading.IsCancellationRequested) return;
                        files.Add(path, content);
                        previous = "";
                        AddChip(path, content.Length);
                    }
                    catch (OperationCanceledException) when (reading.IsCancellationRequested) { return; }
                    catch (Exception ex)
                    {
                        string reason = ex is InvalidDataException && ex.Message.Length < 160 ? ex.Message :
                            L10n.Get("ReadError");
                        errors.Add(name + " · " + reason);
                    }
                    if (errors.Count >= 3)
                    {
                        errors.Add(L10n.Get("Check"));
                        break;
                    }
                }
                Status(string.Join("\n", errors));
                Input.Focus();
            }
            finally
            {
                if (projectIndex != null && scan == null && !paused) StartScan(false, Array.Empty<string>());
                importing = false;
                UpdateSidebar();
                Send.IsEnabled = true;
            }
        }

        private void AddChip(string path, int length)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = Path.GetFileName(path), MaxWidth = 198, FontSize = 15,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var remove = new Button { Content = "×", ToolTip = L10n.Get("Remove"), Padding = new Thickness(10, 2, 10, 2),
                Background = Brushes.Transparent, Foreground = Brushes.Maroon };
            row.Children.Add(remove);
            var chip = new Border { Child = row, Background = Brushes.White, CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 3, 0, 3),
                ToolTip = path + "\n" + string.Format(L10n.Get("Chars"), length) };
            remove.Click += (s, e) =>
            {
                files.Remove(path);
                Attachments.Children.Remove(chip);
                previous = "";
                Status("");
                if (files.Count == 0 && !WebSearch.Enabled) Hint.Text = L10n.Get("Hint");
            };
            Attachments.Children.Add(chip);
            if (!WebSearch.Enabled) Hint.Text = L10n.Get("FileHint");
        }

        // Keep the opening context, then rank passages across the entire file.
        internal static string Excerpt(string text, string question, int limit)
        {
            if (text.Length <= limit) return text;
            int size = Math.Min(420, limit / 3);
            var terms = Retrieval.Terms(question);
            int count = (text.Length + size - 1) / size;
            int take = limit / size;
            var selected = new HashSet<int> { 0 };
            var scored = new List<KeyValuePair<int, int>>();
            for (int i = 1; i < count; i++)
            {
                string section = Passage(text, i, size);
                int score = terms.Where(t => section.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Sum(t => t.Length * t.Length);
                if (score > 0) scored.Add(new KeyValuePair<int, int>(i, score));
            }
            foreach (var match in scored.OrderByDescending(x => x.Value).Take(take - 1)) selected.Add(match.Key);
            for (int i = 1; i < take && selected.Count < take; i++)
                selected.Add((count - 1) * i / (take - 1));
            return string.Join("\n…\n", selected.OrderBy(i => i).Select(i => Passage(text, i, size)));
        }

        private static string Passage(string text, int index, int size)
        {
            int start = index * size;
            int end = Math.Min(text.Length, start + size);
            int line = text.LastIndexOf('\n', start, Math.Min(80, start + 1));
            if (line >= 0) start = line + 1;
            else start = Math.Max(0, start - Math.Min(24, size / 4));
            if (end < text.Length)
            {
                int next = text.IndexOf('\n', end, Math.Min(80, text.Length - end));
                if (next >= 0) end = next;
                if (char.IsHighSurrogate(text[end - 1])) end--;
            }
            if (start < text.Length && char.IsLowSurrogate(text[start])) start++;
            return text.Substring(start, Math.Max(0, end - start));
        }
    }
}
