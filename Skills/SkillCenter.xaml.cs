using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Your_Maid
{
    public partial class SkillCenter : Window
    {
        private SkillCatalog catalog;
        private Dictionary<SkillDefinition,string> online;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        private void LocalOnly(object sender, RoutedEventArgs e)
        {
            online = null;
            LocalButton.Visibility = Visibility.Collapsed;
            Help.Text = L10n.Get("SkillHelp");
            Render();
        }

        private async void BrowseOnline(object sender, RoutedEventArgs e)
        {
            await OnlineAction(async () => {
                var items = await OfficialLibrary.Browse(lifetime.Token);
                lifetime.Token.ThrowIfCancellationRequested();
                online = items;
                LocalButton.Visibility = Visibility.Visible;
                Help.Text = L10n.Get("OnlineHelp");
                Render();
            });
        }

        private async void DownloadSkill(SkillDefinition skill)
        {
            string hash = online[skill];
            await OnlineAction(async () => {
                var text = await OfficialLibrary.Download(hash,lifetime.Token);
                lifetime.Token.ThrowIfCancellationRequested();
                var actual=SkillDefinition.Parse(skill.Id,text,false);
                if (!actual.Tools.SequenceEqual(skill.Tools) || actual.Title!=skill.Title ||
                    actual.Description!=skill.Description) throw new InvalidDataException();
                Attempt(() => Install(skill.Id,text));
            });
        }

        private async Task OnlineAction(Func<Task> action)
        {
            if (!BrowseButton.IsEnabled) return;
            ImportButton.IsEnabled = BrowseButton.IsEnabled = LocalButton.IsEnabled = Query.IsEnabled = Rows.IsEnabled = false;
            Status.Text = L10n.Get("Loading");
            try { await action(); }
            catch (Exception ex) when (ex is System.Net.Http.HttpRequestException || ex is OperationCanceledException ||
                ex is IOException || ex is ObjectDisposedException)
            {
                Status.Text = L10n.Get("LibraryOffline");
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is FormatException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is System.Security.Cryptography.CryptographicException ||
                ex is KeyNotFoundException || ex is YamlDotNet.Core.YamlException)
            {
                Status.Text = L10n.Get("LibraryInvalid");
            }
            finally
            {
                ImportButton.IsEnabled = BrowseButton.IsEnabled = LocalButton.IsEnabled = Query.IsEnabled = Rows.IsEnabled = true;
            }
        }
        private readonly Action<SkillDefinition> select;
        private SkillDefinition current;
        private readonly string featuredText = SkillCatalog.Featured();
        private readonly SkillDefinition featured;

        internal SkillCenter(Action<SkillDefinition> choose, SkillDefinition selected)
        {
            select = choose;
            current = selected;
            featured = SkillDefinition.Parse("weekly-report",featuredText,false);
            InitializeComponent();
            MaxWidth=Math.Max(MinWidth,SystemParameters.WorkArea.Width);
            MaxHeight=Math.Max(MinHeight,SystemParameters.WorkArea.Height);
            if (Preferences.LargeText) FontSize = 19;
            Closed += (s,e) => lifetime.Cancel();
            BrowseButton.IsEnabled = ImportButton.IsEnabled = false;
            Status.Text = L10n.Get("Loading");
            Loaded += async (s,e) => {
                catalog = await Task.Run(() => SkillCatalog.Load());
                BrowseButton.IsEnabled = ImportButton.IsEnabled = true;
                Render();
            };
        }

        private void Search(object sender, TextChangedEventArgs e) => Render();
        private void Clear(object sender, RoutedEventArgs e) => Query.Clear();

        private void Render()
        {
            if (catalog == null) return;
            Rows.Children.Clear();
            var list = catalog.Entries.ToList();
            if (online != null)
            {
                foreach (var skill in online.Keys)
                {
                    var installed = list.FirstOrDefault(s => s.Id == skill.Id);
                    AddRow(installed ?? skill, installed == null);
                }
            }
            else
            {
            if (!list.Any(s => s.Id == featured.Id)) AddRow(featured,true);
            foreach (var skill in list) AddRow(skill,false);
            }
            Status.Text = Rows.Children.Count == 0 ? L10n.Get("NoSkillMatch") : "";
            if (catalog.Skipped > 0) Status.Text += "  " + L10n.Get("SkippedSkills") + " (" + catalog.Skipped + ")";
        }

        private void AddRow(SkillDefinition skill, bool available)
        {
            string haystack = skill.Title + " " + skill.Details + " " + skill.Id;
            if (haystack.IndexOf(Query.Text.Trim(),StringComparison.CurrentCultureIgnoreCase) < 0) return;
            bool enabled = !available && catalog.Enabled(skill);
            var row = new DockPanel();
            var buttons = new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center };
            DockPanel.SetDock(buttons,Dock.Right);
            row.Children.Add(buttons);
            if (available && online != null)
                buttons.Children.Add(Command("DownloadSkill", () => DownloadSkill(skill)));
            else if (available)
                buttons.Children.Add(Command("InstallSkill", () => Install(skill.Id,featuredText)));
            else
            {
                buttons.Children.Add(Command(enabled ? "DisableSkill" : "EnableSkill", () => {
                    catalog.SetEnabled(skill,!enabled);
                    if (enabled && current?.Id == skill.Id) { current = null; select(null); }
                    Render();
                }));
                if (enabled) buttons.Children.Add(Command("UseNow", () => { select(skill); Close(); }));
            }
            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text=skill.Title, FontWeight=FontWeights.Bold, TextWrapping=TextWrapping.Wrap });
            string source = available && online != null ? "OfficialSource" : available ? "AvailableSkill" : skill.BuiltIn ? "BuiltInSkill" : "LocalSkill";
            info.Children.Add(new TextBlock { Text=L10n.Get(source) + (available ? "" : " · " + L10n.Get(enabled ? "SkillOn" : "SkillOff")) + " · " + skill.Id,
                Foreground=Brushes.MediumVioletRed, TextWrapping=TextWrapping.Wrap });
            info.Children.Add(new TextBlock { Text=skill.Details, TextWrapping=TextWrapping.Wrap });
            row.Children.Add(info);
            Rows.Children.Add(new Border { Child=row, Background=Brushes.White, CornerRadius=new CornerRadius(10),
                Padding=new Thickness(14), Margin=new Thickness(0,0,4,8) });
        }

        private Button Command(string key, Action action)
        {
            var button = new Button { Content=L10n.Get(key) };
            button.Click += (s,e) => Attempt(action);
            return button;
        }

        private void Attempt(Action action)
        {
            try { action(); }
            catch (InvalidDataException ex)
            {
                Status.Text = L10n.Get(ex.Message == "DuplicateSkill" || ex.Message == "SkillLimit"
                    ? ex.Message : "InvalidSkill");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Status.Text = L10n.Get("SkillAccess");
            }
            catch (Exception ex) when (ex is YamlDotNet.Core.YamlException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is FormatException || ex is OverflowException)
            {
                Status.Text = L10n.Get("InvalidSkill");
            }
        }

        private void Install(string folder, string text)
        {
            var skill = catalog.Install(folder,text);
            if (Query.Text.Length==0) Render();
            else Query.Clear();
            Status.Text = L10n.Get("InstalledSkill") + " · " + skill.Title;
        }

        private void Import(object sender, RoutedEventArgs e)
        {
            var picker = new OpenFileDialog { Filter="SKILL.md|SKILL.md", Title=L10n.Get("ImportSkill") };
            if (picker.ShowDialog(this) != true) return;
            LocalOnly(null,null);
            Attempt(() => Install(new DirectoryInfo(Path.GetDirectoryName(picker.FileName)).Name,
                SkillCatalog.ImportText(picker.FileName)));
        }
    }
}
