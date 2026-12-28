using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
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
                Filter = L10n.Get("Supported") + "|*.docx;*.doc;*.xlsx;*.xls;*.xlsm;*.xlsb;*.pdf;*.txt;*.csv;*.tsv;*.md;*.png;*.jpg;*.jpeg;*.bmp|" + L10n.Get("All") + "|*.*"
            };
            var folder = historyStore?.ActiveProject.Folder;
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                dialog.InitialDirectory = folder;
                dialog.RestoreDirectory = true;
            }
            if (dialog.ShowDialog(this) == true) _ = ImportAsync(dialog.FileNames);
        }

        private void PasteShortcut(object sender, KeyEventArgs e)
        {
            if (!Input.IsEnabled || Input.IsReadOnly || SearchBox.IsKeyboardFocusWithin) return;
            if ((e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control) ||
                (e.Key == Key.Insert && Keyboard.Modifiers == ModifierKeys.Shift))
            {
                e.Handled = true;
                PasteChat();
            }
        }

        private void PasteClick(object sender, RoutedEventArgs e) => PasteChat();

        private void CanPasteCommand(object sender, CanExecuteRoutedEventArgs e)
        {
            if (e.Command != ApplicationCommands.Paste) return;
            // TextBox normally disables Paste when the clipboard contains only an image.
            e.CanExecute = Input.IsEnabled && !Input.IsReadOnly;
            e.Handled = true;
        }

        private void PasteCommand(object sender, ExecutedRoutedEventArgs e)
        {
            if (e.Command != ApplicationCommands.Paste) return;
            e.Handled = true;
            PasteChat();
        }

        // Keep clipboard access replaceable for isolated WPF command tests.
        internal Func<IDataObject> ReadClipboard = Clipboard.GetDataObject;

        private void PasteChat()
        {
            if (!Input.IsEnabled || Input.IsReadOnly) { Status(L10n.Get("Busy")); return; }
            Input.Focus();
            try
            {
                var data = ReadClipboard();
                if (data != null && AcceptAttachment(data)) return;
                var text = data?.GetData(DataFormats.UnicodeText) as string ?? data?.GetData(DataFormats.Text) as string;
                if (string.IsNullOrEmpty(text)) { Status(L10n.Get("PasteUnavailable")); return; }
                text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
                if (text.Length > Input.MaxLength - Input.Text.Length + Input.SelectionLength)
                {
                    Status(L10n.Get("PasteLimit"));
                    return;
                }
                int start = Input.SelectionStart;
                Input.SelectedText = text;
                Input.Select(start + text.Length, 0);
                Status("");
            }
            catch (System.Runtime.InteropServices.ExternalException) { Status(L10n.Get("PasteUnavailable")); }
        }

        private static bool HasAttachment(IDataObject data) =>
            data.GetDataPresent(DataFormats.FileDrop, false) ||
            ((data.GetDataPresent(DataFormats.Bitmap) || data.GetDataPresent("PNG") || data.GetDataPresent("image/png")) &&
             (!data.GetDataPresent(DataFormats.UnicodeText) || string.IsNullOrEmpty(data.GetData(DataFormats.UnicodeText) as string)));

        private bool AcceptAttachment(IDataObject data)
        {
            try
            {
                if (!HasAttachment(data)) return false;
                if (importing || generation != null) { Status(L10n.Get("Busy")); return true; }
                if (files.Count >= 5) { Status(L10n.Get("Limit")); return true; }
                if (data.GetData(DataFormats.FileDrop, false) is string[] paths)
                {
                    _ = ImportAsync(paths);
                    return true;
                }
                BitmapSource image;
                if (data.GetData(DataFormats.Bitmap) is BitmapSource source)
                {
                    ScreenshotReader.CheckSize(source);
                    image = new WriteableBitmap(source);
                    image.Freeze();
                }
                else if ((data.GetData("PNG") ?? data.GetData("image/png")) is Stream stream)
                    image = ScreenshotReader.Decode(stream);
                else { Status(L10n.Get("ReadError")); return true; }
                _ = ImportAsync(new[] { "Screenshot-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".png" }, image);
            }
            catch (InvalidDataException ex) { Status(ex.Message == L10n.Get("Size") || ex.Message == L10n.Get("ImageSize")
                ? ex.Message : L10n.Get("ReadError")); }
            catch (Exception) { Status(L10n.Get("ReadError")); }
            return true;
        }

        private void DragFiles(object sender, DragEventArgs e)
        {
            if (!HasAttachment(e.Data)) return;
            e.Handled = true;
            e.Effects = !ChatBody.IsEnabled || importing || generation != null ? DragDropEffects.None : DragDropEffects.Copy;
        }

        private void DropFiles(object sender, DragEventArgs e)
        {
            if (ChatBody.IsEnabled) e.Handled = AcceptAttachment(e.Data);
        }

        private void Status(string message)
        {
            FileStatus.Text = message;
            FileStatus.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task ImportAsync(string[] paths, BitmapSource image = null)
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
                        var content = ScreenshotReader.Supports(path)
                            ? await Task.Run(() => ScreenshotReader.ReadAsync(path, image, reading.Token), reading.Token)
                            : await Task.Run(() => index == null ? DocumentReader.Read(path, reading.Token)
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
            row.Children.Add(new TextBlock { Text = (ScreenshotReader.Supports(path) ? "OCR · " : "") + Path.GetFileName(path), MaxWidth = 198, FontSize = 15,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var remove = new Button { Content = "×", ToolTip = L10n.Get("Remove"), Padding = new Thickness(10, 2, 10, 2),
                Background = Brushes.Transparent, Foreground = Brushes.Maroon };
            row.Children.Add(remove);
            var chip = new Border { Child = row, Background = Brushes.White, CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 4, 8, 0), Padding = new Thickness(10, 3, 0, 3),
                ToolTip = path + "\n" + string.Format(L10n.Get("Chars"), length) };
            if (ScreenshotReader.Supports(path))
                chip.ToolTip = new TextBlock { Text = length > 600 ? files[path].Substring(0, 600) + "…" : files[path],
                    TextWrapping = TextWrapping.Wrap, MaxWidth = 420, MaxHeight = 300 };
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
