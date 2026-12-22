using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Your_Maid
{
    public partial class ProjectFilesWindow : Window
    {
        internal ProjectFilesWindow()
        {
            InitializeComponent();
            Attach.IsEnabled = false;
            Docs.SelectionChanged += (s,e) => Attach.IsEnabled = Docs.SelectedItems.Count > 0;
        }

        private void Accept(object sender, RoutedEventArgs e) => DialogResult = true;

        internal void ShowItems(List<ProjectIndex.Item> items)
        {
            var selected = new HashSet<string>(Docs.SelectedItems.Cast<ProjectIndex.Item>().Select(i => i.Path));
            Docs.ItemsSource = items;
            foreach (var item in items.Where(i => selected.Contains(i.Path))) Docs.SelectedItems.Add(item);
            Stats.Text = string.Format(L10n.Get("FileStats"), items.Count, items.Sum(i => i.Cached) / 1048576.0);
        }
    }

    public partial class ChatWindow
    {
        private ProjectIndex projectIndex;
        private FileSystemWatcher watcher;
        private readonly DispatcherTimer changes = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private CancellationTokenSource scan;
        private ProjectFilesWindow fileWindow;
        private string scanNote = "";
        private readonly HashSet<string> pendingPaths = new HashSet<string>(StringComparer.Ordinal);
        private int watcherError, retry;
        private bool paused;
        private List<ProjectIndex.Item> indexed = new List<ProjectIndex.Item>();

        private void ReleaseIndex()
        {
            changes.Stop();
            changes.Tick -= CheckChanges;
            watcher?.Dispose();
            watcher = null;
            scan?.Cancel();
            scan = null;
            projectIndex = null;
            indexed = new List<ProjectIndex.Item>();
            paused = false;
            lock (pendingPaths) pendingPaths.Clear();
            watcherError = retry = 0;
        }

        private void BindIndex(ChatHistory.Project project)
        {
            if (projectIndex != null && projectIndex.Database == historyStore.IndexPath &&
                projectIndex.Root == project.Folder && projectIndex.Recursive == project.IncludeSubs &&
                projectIndex.Watch == project.Watch)
            {
                SetNote(scanNote);
                return;
            }
            ReleaseIndex();
            if (project.Id == 0) return;
            projectIndex = new ProjectIndex(historyStore.IndexPath, project);
            changes.Tick += CheckChanges;
            changes.Start();
            StartScan();
        }

        private void WatchFolder()
        {
            if (watcher != null || !projectIndex.Watch || !Directory.Exists(projectIndex.Root)) return;
            try
            {
                watcher = new FileSystemWatcher(projectIndex.Root) {
                    IncludeSubdirectories = projectIndex.Recursive,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.DirectoryName
                };
                watcher.Created += ChangedFile;
                watcher.Deleted += ChangedFile;
                watcher.Changed += ChangedFile;
                watcher.Renamed += ChangedFile;
                watcher.Error += (s,e) => Interlocked.Exchange(ref watcherError,1);
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) when (ProjectIndex.FileError(ex) || ex is System.ComponentModel.Win32Exception)
            {
                watcher?.Dispose();
                watcher = null;
            }
        }

        private void ChangedFile(object sender, FileSystemEventArgs e)
        {
            var index = projectIndex;
            if (index == null || e.FullPath.StartsWith(index.Database, StringComparison.OrdinalIgnoreCase)) return;
            lock (pendingPaths)
            {
                if (watcher != sender || pendingPaths.Count > 128) return;
                pendingPaths.Add(e.FullPath);
                if (e is RenamedEventArgs renamed) pendingPaths.Add(renamed.OldFullPath);
            }
        }

        private void CheckChanges(object sender, EventArgs args)
        {
            if (paused || scan != null || projectIndex == null || !projectIndex.Watch) return;
            if (Interlocked.Exchange(ref watcherError,0) != 0)
            {
                watcher?.Dispose();
                watcher = null;
                StartScan();
                return;
            }
            string[] paths;
            lock (pendingPaths)
            {
                paths = pendingPaths.ToArray();
                pendingPaths.Clear();
            }
            if (paths.Length > 0)
                StartScan(false, paths.Length > 128 ? null : paths);
            else if (watcher == null && ++retry >= 15) StartScan();
        }

        private void SetNote(string key)
        {
            scanNote = key;
            string note = key.Length == 0 ? "" : L10n.Get(key);
            FilesButton.Content = L10n.Get("ProjectFiles") + " · " + indexed.Count;
            FilesButton.ToolTip = note.Length > 0 ? note : projectIndex?.Root;
            if (fileWindow == null) return;
            fileWindow.ScanNote.Text = note;
            fileWindow.Refresh.Content = L10n.Get(scan == null ? "Rescan" : "Stop");
            fileWindow.Clear.IsEnabled = scan == null;
        }

        private async void StartScan(bool clear = false, string[] paths = null)
        {
            if (scan != null || projectIndex == null) return;
            var index = projectIndex;
            paused = false;
            retry = 0;
            WatchFolder();
            using (var request = new CancellationTokenSource())
            {
                scan = request;
                SetNote("Scanning");
                var progress = new Progress<int>(count =>
                {
                    if (scan == request && fileWindow != null)
                        fileWindow.ScanNote.Text = L10n.Get("Scanning") + " " + count;
                });
                bool cachedListOnly = paths != null && paths.Length == 0;
                string note = "";
                try
                {
                    bool complete = await Task.Run(() =>
                    {
                        if (clear) index.Clear();
                        if (cachedListOnly) return true;
                        return index.Scan(request.Token, ((IProgress<int>)progress).Report, paths);
                    }, request.Token);
                    var items = await Task.Run(() => index.Items(), request.Token);
                    if (scan != request) return;
                    request.Token.ThrowIfCancellationRequested();
                    indexed = items;
                    fileWindow?.ShowItems(items);
                    if (cachedListOnly && !Directory.Exists(index.Root))
                    {
                        note = "MissingFolder";
                        return;
                    }
                    FolderLabel.Text = index.Root;
                    if (!complete) note = "ScanSkipped";
                    else if (index.Watch && watcher == null) note = "WatchFallback";
                }
                catch (OperationCanceledException) { note = "ScanPaused"; }
                catch (Exception ex) when (ProjectIndex.FileError(ex) || ex is Microsoft.Data.Sqlite.SqliteException)
                {
                    if (scan != request) return;
                    note = Directory.Exists(index.Root) ? "ScanFailed" : "MissingFolder";
                    if (clear)
                    {
                        indexed = new List<ProjectIndex.Item>();
                        fileWindow?.ShowItems(indexed);
                    }
                    if (note == "MissingFolder")
                    {
                        indexed = new List<ProjectIndex.Item>();
                        fileWindow?.ShowItems(indexed);
                        FolderLabel.Text = L10n.Get(note);
                        watcher?.Dispose();
                        watcher = null;
                    }
                }
                finally
                {
                    if (scan == request)
                    {
                        scan = null;
                        SetNote(note);
                    }
                }
            }
        }

        private void ShowProjectFiles(object sender, RoutedEventArgs e)
        {
            if (Busy || projectIndex == null) return;
            var dialog = new ProjectFilesWindow { Owner = this };
            fileWindow = dialog;
            dialog.LocationLabel.Text = projectIndex.Root;
            dialog.LocationLabel.ToolTip = projectIndex.Root;
            dialog.ShowItems(indexed);
            SetNote(scanNote);
            dialog.Refresh.Click += (s,args) =>
            {
                if (scan == null) StartScan();
                else { paused = true; scan.Cancel(); }
            };
            dialog.Clear.Click += (s,args) => StartScan(true);
            bool attach = dialog.ShowDialog() == true;
            fileWindow = null;
            if (attach) _ = ImportAsync(dialog.Docs.SelectedItems.Cast<ProjectIndex.Item>().Select(i => i.Path).ToArray());
        }
    }
}
