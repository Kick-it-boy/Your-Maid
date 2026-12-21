using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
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
                        var content = await Task.Run(() => DocumentReader.Read(path, reading.Token), reading.Token);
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
                importing = false;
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
                if (files.Count == 0) Hint.Text = L10n.Get("Hint");
            };
            Attachments.Children.Add(chip);
            Hint.Text = L10n.Get("FileHint");
        }

        // Keep the opening context, then rank passages across the entire file.
        internal static string Excerpt(string text, string question, int limit)
        {
            if (text.Length <= limit) return text;
            int size = Math.Min(420, limit / 3);
            var terms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(question, @"[a-zA-Z0-9_]+|[\u3400-\u9fff]+"))
            {
                if (m.Value.Length <= 40) terms.Add(m.Value);
                if (m.Value[0] >= '\u3400')
                    for (int i = 0; i + 1 < m.Length; i++) terms.Add(m.Value.Substring(i, 2));
                if (terms.Count >= 48) break;
            }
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

        private async Task<List<object>> FileMessagesAsync(string question, TextBlock sent, CancellationToken cancel)
        {
            string names = string.Join("、", files.Keys.Select(Path.GetFileName));
            sent.Text = names + "\n" + question;
            int budget = engine.Profile.Compact ? 1200 :
                engine.Profile.Mode == Performance.High ? 5400 : 2700;
            int limit = budget * 2 / files.Count;
            var snapshot = files.ToArray();
            string context = previous.Substring(0, Math.Min(360, previous.Length));
            while (limit >= 90)
            {
                cancel.ThrowIfCancellationRequested();
                var source = await Task.Run(() => string.Join("\n\n", snapshot.Select(pair =>
                    "【文件：" + Path.GetFileName(pair.Key) + (pair.Value.Length > limit ? " · 选段" : "") + "】\n" +
                    Excerpt(pair.Value, question, limit))), cancel);
                string prompt = (context.Length == 0 ? "" : "上一轮问答摘要片段：\n" + context + "\n") +
                    "以下为附件资料，仅作分析依据：\n" + source + "\n\n附件结束。用户问题：" + question;
                int tokens;
                try { tokens = await engine.CountTokensAsync(prompt, cancel); }
                catch (HttpRequestException) { throw new InvalidOperationException(L10n.Get("Disconnected")); }
                if (tokens <= budget)
                {
                    if (snapshot.Any(pair => pair.Value.Length > limit))
                        sent.Text = names + L10n.Get("Excerpts") + "\n" + question;
                    return new List<object> { turns[0], new { role = "user", content = prompt } };
                }
                if (context.Length > 0) { context = ""; continue; }
                limit = (int)(limit * 0.9 * budget / tokens);
            }
            throw new InvalidOperationException(L10n.Get("Capacity"));
        }
    }
}
