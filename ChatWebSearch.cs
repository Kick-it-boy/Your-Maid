using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Your_Maid.Search;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private bool webRunning, webReading, webAnswering;
        private readonly HashSet<SearchSource> webSources = new HashSet<SearchSource>();
        private IReadOnlyList<PageResult> webPages;
        private string webContext;
        private bool webFollowing;
        private string webNotice;
        private static readonly Regex SensitiveSearch = new Regex(
            @"@|[a-z]:[\\/]|\\\\|(?:\d[\s-]?){7}|密码|密钥|口令|パスワード|password|secret|token\s*[:=]|contraseña|mot de passe",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private void ResetWebControls()
        {
            webPages = null;
            webContext = null;
            WebToggle.IsChecked = false;
            WebKeywords.Text = "";
            ClearWebNotice();
        }

        private void ClearWebNotice()
        {
            webNotice = null;
            RefreshWebControls();
        }

        private void ToggleWeb(object sender, RoutedEventArgs e)
        {
            bool enable = WebToggle.IsChecked == true;
            WebToggle.IsChecked = WebSearch.SetEnabled(enable);
            if (!enable && webPages != null)
                webPages = webPages.Select(p => new PageResult(new SearchHit(p.Hit.Title,p.Hit.Url,""))).ToArray();
            if (webRunning && !WebSearch.Enabled) generation?.Cancel();
            webNotice = enable && !WebSearch.Enabled ? "WebSearchUnavailable" : null;
            RefreshWebControls();
            Input.Focus();
        }

        private void RefreshWebControls()
        {
            bool online = WebSearch.Enabled;
            WebToggle.IsEnabled = !temporary && (!Busy || webRunning);
            WebToggle.ToolTip = L10n.Get(temporary ? "WebSearchPrivate" : "WebSearchDisclosure");
            WebToggle.FontSize = WebStatus.FontSize = Preferences.LargeText ? 17 : 14;
            WebProgress.IsIndeterminate = webRunning;
            WebKeywords.Visibility = WebProgress.Visibility = webRunning ? Visibility.Visible : Visibility.Collapsed;
            WebStatus.Text = webAnswering ? L10n.Get(webFollowing ? "WebFollowing" : "WebAnswering") :
                webRunning ? L10n.Get(webReading ? "WebReading" : "WebSearchSearching") +
                (webSources.Count > 0 ? " · " + string.Join(" + ",webSources.Select(s => L10n.Get("WebSource" + s))) : "") :
                webNotice != null ? L10n.Get(webNotice) : online ? L10n.Get("WebModeHint") : "";
            WebStatus.ToolTip = online ? L10n.Get("WebSearchDisclosure") : null;
            WebStatus.Foreground = webNotice != null && webNotice != "WebSearchCancelled" && webNotice != "WebLocal"
                ? Brushes.Firebrick : new SolidColorBrush(Color.FromRgb(123,56,85));
            if (generation != null && !webRunning) return;
            Hint.Text = L10n.Get(online ? "WebInputHint" : files.Count == 0 ? "Hint" : "FileHint");
            Send.Content = L10n.Get(webAnswering ? "Stop" : webRunning ? "WebStop" : online ? "WebSubmit" : "Send");
            Send.ToolTip = webRunning ? L10n.Get("StopTip") : online ? L10n.Get("WebSearchDisclosure") : null;
        }

        private async Task RunWebSearch(string question, SearchPlan plan)
        {
            bool follow = plan.Intent == SearchIntent.FollowUp;
            string keywords = plan.Keywords;
            if (!follow && (keywords.Length == 0 || keywords.Length > 256 || keywords.Any(char.IsControl)))
            {
                webNotice = "WebSearchInvalidQuery";
                RefreshWebControls();
                Input.Focus();
                return;
            }
            if (!follow && SensitiveSearch.IsMatch(question) &&
                MessageBox.Show(this, L10n.Get("WebSensitive") + "\n\n" + keywords + "\n\n" + L10n.Get("WebSearchDisclosure"),
                    L10n.Get("WebSearchTitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (!WebSearch.Enabled || Busy || !IsLoaded) return;

            var request = generation = new CancellationTokenSource();
            webRunning = true;
            webFollowing = follow;
            webNotice = null;
            WebKeywords.Text = keywords;
            Input.IsReadOnly = true;
            Attachments.IsEnabled = Send.IsDefault = false;
            UpdateSidebar();
            try
            {
                var pages = webPages;
                if (!follow)
                {
                    var progress = new Progress<SearchSource>(source => {
                        if (generation != request || request.IsCancellationRequested || !IsLoaded) return;
                        webSources.Add(source);
                        RefreshWebControls();
                    });
                    var result = await WebSearch.SearchWithProgressAsync(keywords, Preferences.Language,
                        Preferences.Mode, request.Token, progress);
                    if (!IsLoaded) return;
                    if (request.IsCancellationRequested || !WebSearch.Enabled)
                    {
                        webNotice = "WebSearchCancelled";
                        return;
                    }
                    if (result.Status != SearchStatus.Success)
                    {
                        webNotice = "WebSearch" + result.Status;
                        return;
                    }

                    webReading = Preferences.Mode != Performance.Eco;
                    RefreshWebControls();
                    pages = await WebSearch.ReadPagesAsync(result,Preferences.Language,Preferences.Mode,request.Token);
                }
                request.Token.ThrowIfCancellationRequested();
                if (!IsLoaded || !WebSearch.Enabled) return;
                BeginReply(question,AddMessage(question,true));
                activeEvidence = EncodeWeb(pages);
                webAnswering = true;
                RefreshWebControls();
                var reply = AddMessage(L10n.Get("WebAnswering"));
                try
                {
                    await AnswerFromPages(question, pages, reply, request.Token);
                    if (webNotice == null)
                    {
                        webPages = pages;
                        UpdateWebContext(question,partialAnswer,follow);
                        FinishReply("complete",partialAnswer);
                        Input.Clear();
                    }
                    else if (webNotice == "Timeout") FinishReply("timeout",partialAnswer);
                    else FinishReply("error",reply.Text);
                }
                catch (OperationCanceledException)
                {
                    FinishReply("stopped",partialAnswer);
                    throw;
                }
                finally
                {
                    if (IsLoaded && WebSearch.Enabled && !request.IsCancellationRequested)
                    {
                        double offset = History.VerticalOffset;
                        if (follow) ShowReferenceLinks(reply,pages);
                        else ShowWebPages(pages);
                        History.ScrollToVerticalOffset(offset);
                    }
                }
            }
            catch (OperationCanceledException) { webNotice = "WebSearchCancelled"; }
            finally
            {
                generation = null;
                request.Dispose();
                webRunning = webReading = webAnswering = false;
                webSources.Clear();
                webFollowing = false;
                WebKeywords.Text = "";
                Input.IsReadOnly = false;
                Attachments.IsEnabled = Send.IsDefault = true;
                UpdateSidebar();
                if (SearchBox.Text.Length > 0) RefreshChats();
                if (IsActive) Input.Focus();
            }
        }

        // Raw excerpts stay in the current view. SQLite stores only titles and links.
        private TextBlock ShowWebPages(IReadOnlyList<PageResult> pages)
        {
            var heading = AddMessage(string.Format(L10n.Get("WebFound"),pages.Count));
            var bubble = (Border)heading.Parent;
            var panel = new StackPanel();
            bubble.Child = panel;
            panel.Children.Add(heading);
            int index = 0;
            foreach (var page in pages)
            {
                var hit = page.Hit;
                panel.Children.Add(new TextBlock {
                    Margin = new Thickness(0,12,0,2), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
                    Text = (++index) + ". " + hit.Title + " · " + hit.SourceLabel(Preferences.Language)
                });
                if (hit.Snippet.Length != 0)
                    panel.Children.Add(new TextBlock { Text = hit.Snippet, TextWrapping = TextWrapping.Wrap });
                var link = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis,
                    FontSize = Preferences.LargeText ? 17 : 14 };
                AddWebLink(link,hit.Url,hit);
                panel.Children.Add(link);
                if (page.Body.Length != 0)
                {
                    var detail = new Expander {
                        Margin = new Thickness(0,5,0,0), Foreground = Brushes.Maroon,
                        Content = new TextBlock { Text = page.Body, TextWrapping = TextWrapping.Wrap,
                            Margin = new Thickness(0,6,0,4), Foreground = Foreground }
                    };
                    string key = hit.Source == SearchSource.Crossref ? "WebAbstract" : "WebExcerpt";
                    detail.SetResourceReference(HeaderedContentControl.HeaderProperty,"Ui." + key + (page.Cached ? "Cached" : ""));
                    panel.Children.Add(detail);
                }
                else if (page.Attempted)
                {
                    var note = new TextBlock { TextWrapping = TextWrapping.Wrap, FontStyle = FontStyles.Italic };
                    note.SetResourceReference(TextBlock.TextProperty,"Ui.WebSnippetOnly");
                    panel.Children.Add(note);
                }
            }
            return heading;
        }
    }
}
