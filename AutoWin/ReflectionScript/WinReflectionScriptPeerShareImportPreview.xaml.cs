using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptPeerShareImportPreview : Window, INotifyPropertyChanged
{
    private readonly ReflectionScriptExtensionMemberPeerShareService peerShareService = new();
    private bool showSafetyReport;
    private string report;
    private string summary;

    public WinReflectionScriptPeerShareImportPreview(IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> items)
    {
        InitializeComponent();
        this.Items = new ObservableCollection<ReflectionScriptExtensionMemberPeerSharePreviewItem>(items ?? []);
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in this.Items)
        {
            item.PropertyChanged += item_PropertyChanged;
        }

        RefreshReport();
        this.DataContext = this;
        this.gridMembers.SelectedIndex = this.Items.Count > 0 ? 0 : -1;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public ObservableCollection<ReflectionScriptExtensionMemberPeerSharePreviewItem> Items { get; }

    public string Summary
    {
        get => this.summary;
        private set
        {
            if (this.summary == value)
            {
                return;
            }

            this.summary = value;
            OnPropertyChanged(nameof(this.Summary));
        }
    }

    public string Report
    {
        get => this.report;
        private set
        {
            if (this.report == value)
            {
                return;
            }

            this.report = value;
            OnPropertyChanged(nameof(this.Report));
        }
    }

    public IReadOnlyList<KeyValuePair<string, DynMember>> SelectedMembers => this.Items
        .Where(item => item.CanImport && item.IsSelected && item.Member is not null)
        .Select(item => new KeyValuePair<string, DynMember>(item.Key, item.Member))
        .ToList();

    private static string CreateSummary(IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> items)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] itemArray = items?.ToArray() ?? [];
        int importable = itemArray.Count(item => item.CanImport);
        int selected = itemArray.Count(item => item.CanImport && item.IsSelected);
        int safetyBlocked = itemArray.Count(item =>
            string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Denied.ToString(), StringComparison.Ordinal)
            || string.Equals(item.SafetyStatus, ReflectionScriptSafetyStatus.Unknown.ToString(), StringComparison.Ordinal));
        return "Review ReflectionScript EM code exchange. "
            + "Importable: " + importable
            + "; selected: " + selected
            + "; safety blocked: " + safetyBlocked
            + "; total rows: " + itemArray.Length + ".";
    }

    private void item_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReflectionScriptExtensionMemberPeerSharePreviewItem.IsSelected))
        {
            RefreshReport();
        }
    }

    private void bttnSelectImportable_Click(object sender, RoutedEventArgs e)
    {
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in this.Items)
        {
            item.IsSelected = item.CanImport;
        }

        this.gridMembers.Items.Refresh();
        RefreshReport();
    }

    private void bttnClear_Click(object sender, RoutedEventArgs e)
    {
        foreach (ReflectionScriptExtensionMemberPeerSharePreviewItem item in this.Items)
        {
            item.IsSelected = false;
        }

        this.gridMembers.Items.Refresh();
        RefreshReport();
    }

    private void bttnCopyReport_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(this.Report ?? "");
        MessageBox.Show(this, (this.showSafetyReport ? "Safety report" : "Import report") + " copied to clipboard.", this.Title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void bttnShowImportReport_Click(object sender, RoutedEventArgs e)
    {
        this.showSafetyReport = false;
        RefreshReport();
    }

    private void bttnShowSafetyReport_Click(object sender, RoutedEventArgs e)
    {
        this.showSafetyReport = true;
        RefreshReport();
    }

    private void bttnImport_Click(object sender, RoutedEventArgs e)
    {
        if (this.SelectedMembers.Count == 0)
        {
            MessageBox.Show(this, "No importable EMs are selected.", this.Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        this.DialogResult = true;
    }

    private void RefreshReport()
    {
        this.Summary = CreateSummary(this.Items);
        this.Report = this.showSafetyReport
            ? this.peerShareService.CreateSafetyPreviewReport(this.Items)
            : this.peerShareService.CreateImportPreviewReport(this.Items);
    }

    private void OnPropertyChanged(string propertyName)
    {
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
