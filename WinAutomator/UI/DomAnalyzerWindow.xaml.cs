namespace WinAutomator.UI;

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using AutoWin.Display;
using WinAutomator.Api;

public partial class DomAnalyzerWindow : Window
{
    private readonly ObservableCollection<DomAnalyzerPage> pages = [];
    private bool refreshing;

    public DomAnalyzerWindow()
    {
        InitializeComponent();
        this.tabPages.ItemsSource = this.pages;
        this.Loaded += async (_, _) => await RefreshAllAsync();
    }

    private DomAnalyzerPage? SelectedPage => this.tabPages.SelectedItem as DomAnalyzerPage;

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAllAsync();
    }

    private async Task RefreshAllAsync()
    {
        if (this.refreshing)
        {
            return;
        }

        this.refreshing = true;
        this.btnRefresh.IsEnabled = false;
        this.txtStatus.Text = "Discovering connected Chromium sessions and analyzing active tabs...";
        int maximum = int.TryParse(this.txtMaximumElements.Text, out int parsed) ? Math.Clamp(parsed, 1, 5000) : 1000;
        bool visibleOnly = this.chkVisibleOnly.IsChecked.GetValueOrDefault();
        bool includeCrossOriginFrames = this.chkCrossOriginFrames.IsChecked.GetValueOrDefault();
        string filter = this.txtElementFilter.Text?.Trim() ?? "";
        try
        {
            (List<AnalyzedTab> loaded, List<string> errors, string startupMessage) = await Task.Run(
                () => LoadPages(maximum, visibleOnly, filter, includeCrossOriginFrames));
            Dictionary<ChromiumBrowserKind, int> browserCounts = loaded
                .Select(item => item.Browser)
                .Distinct()
                .GroupBy(browser => browser.Kind)
                .ToDictionary(group => group.Key, group => group.Count());
            this.pages.Clear();
            foreach (AnalyzedTab analyzed in loaded)
            {
                this.pages.Add(new DomAnalyzerPage(
                    analyzed.Browser,
                    analyzed.Tab,
                    analyzed.Snapshot,
                    browserCounts[analyzed.Browser.Kind] > 1));
            }

            this.txtEmpty.Visibility = this.pages.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            this.tabPages.Visibility = this.pages.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (this.pages.Count > 0)
            {
                this.tabPages.SelectedIndex = 0;
            }

            string summary = this.pages.Count == 0
                ? "No Chromium active tabs were available."
                : $"Analyzed {this.pages.Count} active tab(s) across {this.pages.Select(page => page.Browser).Distinct().Count()} connected browser session(s).";
            this.txtStatus.Text = string.Join(
                " ",
                new[] { startupMessage, summary, string.Join(" ", errors) }
                    .Where(message => !string.IsNullOrWhiteSpace(message)));
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "DOM analysis failed: " + ex.Message;
            this.txtEmpty.Visibility = Visibility.Visible;
            this.tabPages.Visibility = Visibility.Collapsed;
        }
        finally
        {
            this.refreshing = false;
            this.btnRefresh.IsEnabled = true;
        }
    }

    private static (List<AnalyzedTab> Pages, List<string> Errors, string StartupMessage) LoadPages(
        int maximum,
        bool visibleOnly,
        string filter,
        bool includeCrossOriginFrames)
    {
        List<AnalyzedTab> pages = [];
        List<string> errors = [];
        string startupMessage = EnsureActiveBrowser(errors);
        foreach (ChromiumBrowser browser in WinChromium.GetConnectedBrowsers())
        {
            IReadOnlyList<ChromiumTab> activeTabs;
            try
            {
                activeTabs = browser.GetActiveTabs();
            }
            catch (Exception ex)
            {
                errors.Add(browser.Kind + " discovery failed: " + ex.Message);
                continue;
            }

            foreach (ChromiumTab tab in activeTabs)
            {
                try
                {
                    ChromiumDomSnapshot snapshot = tab.AnalyzeActionableElements(
                        maximum,
                        visibleOnly,
                        filter,
                        includeCrossOriginFrames);
                    pages.Add(new AnalyzedTab(browser, tab, snapshot));
                }
                catch (Exception ex)
                {
                    errors.Add(browser.Kind + " tab '" + tab.Title + "' failed: " + ex.Message);
                }
            }
        }
        return (pages, errors, startupMessage);
    }

    private static string EnsureActiveBrowser(List<string> errors)
    {
        IReadOnlyList<ChromiumBrowser> connected = WinChromium.GetConnectedBrowsers();
        foreach (ChromiumBrowser browser in connected)
        {
            try
            {
                if (browser.GetActiveTabs().Count > 0)
                {
                    return "";
                }
            }
            catch (Exception ex)
            {
                errors.Add(browser.Kind + " active-tab discovery failed: " + ex.Message);
            }
        }

        AppSettings settings = AppSettings.Current;
        if (!settings.DomAnalyzerStartBrowserWhenEmpty)
        {
            return "Automatic browser startup is disabled in Settings.";
        }

        try
        {
            ChromiumBrowser browser;
            if (connected.Count > 0)
            {
                browser = connected[0];
            }
            else
            {
                ChromiumBrowserKind kind = WinChromium.GetPreferredInstalledBrowser(
                    settings.DomAnalyzerBrowserPreference,
                    settings.ChromiumEdgeExecutablePath,
                    settings.ChromiumChromeExecutablePath);
                browser = kind == ChromiumBrowserKind.Edge
                    ? WinChromium.StartEdge(
                        settings.ChromiumEdgeProfileName,
                        "about:blank",
                        reuse: true,
                        settings.ChromiumStartTimeoutMilliseconds,
                        settings.ChromiumEdgeExecutablePath)
                    : WinChromium.StartChrome(
                        settings.ChromiumChromeProfileName,
                        "about:blank",
                        reuse: true,
                        settings.ChromiumStartTimeoutMilliseconds,
                        settings.ChromiumChromeExecutablePath);
            }

            bool createdBlankTab = browser.GetActiveTabs().Count == 0;
            if (createdBlankTab)
            {
                _ = browser.NewTab("about:blank", activate: true, settings.ChromiumStartTimeoutMilliseconds);
            }
            return createdBlankTab
                ? "Opened an analyzable blank tab in " + browser.Kind + "."
                : "Connected DomAnalyzer to the available " + browser.Kind + " tab.";
        }
        catch (Exception ex)
        {
            errors.Add("Automatic browser startup failed: " + ex.Message);
            return "";
        }
    }

    private void TestSelector_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (!RequireSelector(page))
        {
            return;
        }

        try
        {
            int count = page!.GetActiveElement().CountMatches();
            page.SetSelectorMatchCount(count);
            this.txtStatus.Text = count == 1
                ? "PASS: selector matches exactly one element."
                : count == 0
                    ? "Selector does not match any elements."
                    : "Selector matches " + count + " elements. Select a match number from 1 to " + count + ".";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Selector test failed: " + ex.Message;
        }
    }

    private void Highlight_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (!RequireSelector(page))
        {
            return;
        }

        try
        {
            HighlightPage(page!);
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not highlight element: " + ex.Message;
        }
    }

    private void PreviousMatch_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (!RequireSelector(page))
        {
            return;
        }

        page!.MoveMatch(-1);
        HighlightPage(page);
    }

    private void NextMatch_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (!RequireSelector(page))
        {
            return;
        }

        page!.MoveMatch(1);
        HighlightPage(page);
    }

    private void HighlightPage(DomAnalyzerPage page)
    {
        try
        {
            bool found = page.GetActiveElement().Highlight();
            this.txtStatus.Text = found
                ? "Highlighted match " + (page.MatchIndex + 1) + "."
                : "The selector does not have match " + (page.MatchIndex + 1) + ". Test the selector to refresh its match count.";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not highlight element: " + ex.Message;
        }
    }

    private async void ElementFilter_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        await RefreshAllAsync();
    }

    private void ClearHighlight_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (page is null)
        {
            return;
        }

        try
        {
            page.Tab.ClearElementHighlight();
            this.txtStatus.Text = "Page highlight cleared.";
        }
        catch (Exception ex)
        {
            this.txtStatus.Text = "Could not clear highlight: " + ex.Message;
        }
    }

    private void CopySelector_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (RequireSelector(page))
        {
            Copy(page!.ActiveSelector, "Locator copied.");
        }
    }

    private void CopyElement_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (RequireSelector(page))
        {
            Copy(page!.ElementScript, "Element acquisition script copied.");
        }
    }

    private void CopyOperation_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (RequireSelector(page))
        {
            Copy(page!.BuildSelectedOperationScript(), page.SelectedOperation.Name + " script copied.");
        }
    }

    private void PageTreeView_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (page is null)
        {
            this.txtStatus.Text = "Select an analyzed page first.";
            return;
        }

        ChromiumDomSnapshot snapshot = AutoWin.SerializeExt.DeepClone(page.Snapshot);
        WinTreeDisplayer window = new() { Owner = this, Title = "DOM Snapshot - Tree View" };
        window.AddNamedRoots(new ObjectRootSpec(snapshot, page.Snapshot.DocumentTitle));
        window.Show();
    }

    private void PageListView_Click(object sender, RoutedEventArgs e)
    {
        DomAnalyzerPage? page = this.SelectedPage;
        if (page is null)
        {
            this.txtStatus.Text = "Select an analyzed page first.";
            return;
        }

        List<ChromiumDomElementInfo> elements = AutoWin.SerializeExt.DeepClone(page.Snapshot.Elements);
        WinListDisplayer window = new(elements, title: "DOM Snapshot - List View", hostName: "DOM Elements") { Owner = this };
        window.Show();
    }

    private bool RequireSelector(DomAnalyzerPage? page)
    {
        if (page is not null && !string.IsNullOrWhiteSpace(page.ActiveSelector))
        {
            return true;
        }

        this.txtStatus.Text = "Select an element and locator first.";
        return false;
    }

    private void Copy(string value, string status)
    {
        Clipboard.SetText(value ?? "");
        this.txtStatus.Text = status;
    }

    private sealed record AnalyzedTab(
        ChromiumBrowser Browser,
        ChromiumTab Tab,
        ChromiumDomSnapshot Snapshot);
}
