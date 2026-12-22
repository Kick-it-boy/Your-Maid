using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private bool updatingProjects;
        // Blank chats use a separate draft key per project. Saved chat IDs are positive.
        private long DraftKey => historyStore.Current == 0 ? -historyStore.ProjectId : historyStore.Current;

        private void RememberDraft()
        {
            if (Input.Text.Length > 0) drafts[DraftKey] = Input.Text;
            else drafts.Remove(DraftKey);
        }

        private void RefreshProjects()
        {
            updatingProjects = true;
            try
            {
                var p = historyStore.ActiveProject;
                ProjectPicker.ItemsSource = historyStore.Projects();
                ProjectPicker.SelectedValue = p.Id;
                ProjectBar.Visibility = p.Id == 0 ? Visibility.Collapsed : Visibility.Visible;
                ProjectTitle.Text = p.Name;
                BindIndex(p);
                FolderLabel.ToolTip = p.Folder;
                FolderLabel.Text = Directory.Exists(p.Folder) ? p.Folder : L10n.Get("MissingFolder");
            }
            finally { updatingProjects = false; }
        }

        private void ProjectChanged(object sender, SelectionChangedEventArgs args)
        {
            if (updatingProjects || Busy || historyStore == null) return;
            if (ProjectPicker.SelectedItem is ChatHistory.Project project && project.Id != historyStore.ProjectId)
                AccessHistory(() => SwitchProject(project.Id));
        }

        private void SwitchProject(long id)
        {
            RememberDraft();
            search?.Cancel();
            historyStore.LoadProject(id);
            RefreshProjects();
            RestoreChat();
            if (SearchBox.Text.Length > 0) SearchBox.Clear();
            else RefreshChats();
            Input.Focus();
        }

        private void NewProject(object sender, RoutedEventArgs e) => ShowProjectDialog(null);
        private void EditProject(object sender, RoutedEventArgs e) => ShowProjectDialog(historyStore?.ActiveProject);

        private void ShowProjectDialog(ChatHistory.Project existing)
        {
            if (historyStore == null || Busy) return;
            var dialog = new ProjectWindow(existing) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            AccessHistory(() =>
            {
                long id = historyStore.SaveProject(existing?.Id ?? 0, dialog.ProjectName.Text,
                    dialog.Folder.Text, dialog.Notes.Text, dialog.Subfolders.IsChecked == true,
                    dialog.WatchChanges.IsChecked == true);
                if (existing == null) SwitchProject(id);
                else
                {
                    historyStore.LoadProject(id);
                    RefreshProjects();
                    turns[0] = SystemMessage();
                }
            });
        }
    }

    public partial class ProjectWindow : Window
    {
        private readonly long? editing;
        internal ProjectWindow(ChatHistory.Project project)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height;
            editing = project?.Id;
            Title = L10n.Get(project == null ? "NewProject" : "EditProject");
            ProjectName.Text = project?.Name ?? "";
            Folder.Text = project?.Folder ?? "";
            Subfolders.IsChecked = project?.IncludeSubs ?? true;
            WatchChanges.IsChecked = project?.Watch ?? true;
            Notes.Text = project?.Instructions ?? "";
            Loaded += (s,e) => ProjectName.Focus();
        }

        private sealed class PickerOwner : Forms.IWin32Window
        {
            public IntPtr Handle { get; set; }
        }

        private void Browse(object sender, RoutedEventArgs e)
        {
            using (var picker = new Forms.FolderBrowserDialog {
                Description = L10n.Get("Folder"), ShowNewFolderButton = false,
                SelectedPath = Directory.Exists(Folder.Text) ? Folder.Text : ""
            })
            {
                var owner = new PickerOwner { Handle = new System.Windows.Interop.WindowInteropHelper(this).Handle };
                if (picker.ShowDialog(owner) != Forms.DialogResult.OK) return;
                Folder.Text = picker.SelectedPath;
                if (string.IsNullOrWhiteSpace(ProjectName.Text))
                    ProjectName.Text = new DirectoryInfo(Folder.Text).Name;
                Warning.Text = "";
            }
        }

        private void Save(object sender, RoutedEventArgs e)
        {
            var projects = ((ChatWindow)Owner).ProjectPicker.Items.OfType<ChatHistory.Project>();
            if (string.IsNullOrWhiteSpace(ProjectName.Text) || projects.Any(p => p.Id != editing &&
                string.Equals(p.Label, ProjectName.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                Warning.Text = L10n.Get("InvalidProject");
                ProjectName.Focus();
                return;
            }
            if (!Directory.Exists(Folder.Text)) { Warning.Text = L10n.Get("MissingFolder"); return; }
            DialogResult = true;
        }
    }
}
