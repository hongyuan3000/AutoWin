namespace WinAutomator.Demo;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinAutomator.Api;

public enum InvoiceDemoToolKind
{
    Inbox,
    InvoiceViewer,
    PurchasingPortal,
    ReceivingRegister,
    ApprovalPortal,
    CaseArchive
}

public partial class InvoiceDemoToolWindow : Window
{
    private readonly InvoiceDemoEnvironmentController controller;
    private readonly InvoiceDemoWorkflow workflow;
    private readonly Dictionary<InvoiceDemoDecisionKind, Button> decisionButtons = [];
    private TextBox? primarySearchBox;
    private Button? primarySearchButton;
    private TextBox? copySource;
    private string searchText = "";
    private bool showSearchResult;
    private string localStatus = "Ready — synthetic application";

    public InvoiceDemoToolWindow(
        InvoiceDemoToolKind toolKind,
        InvoiceDemoEnvironmentController controller,
        InvoiceDemoWorkflow workflow)
    {
        InitializeComponent();
        this.ToolKind = toolKind;
        this.controller = controller;
        this.workflow = workflow;
        this.Title = GetWindowTitle(toolKind);
        RefreshView();
    }

    public InvoiceDemoToolKind ToolKind { get; }

    public void RefreshView()
    {
        if (!this.Dispatcher.CheckAccess())
        {
            _ = this.Dispatcher.BeginInvoke(RefreshView);
            return;
        }

        this.bodyPanel.Children.Clear();
        (string title, string subtitle) = GetHeader(this.ToolKind);
        this.txtToolTitle.Text = title;
        this.txtToolSubtitle.Text = subtitle;
        this.txtStatus.Text = this.localStatus;
        this.primarySearchBox = null;
        this.primarySearchButton = null;
        this.copySource = null;
        this.decisionButtons.Clear();
        switch (this.ToolKind)
        {
            case InvoiceDemoToolKind.Inbox:
                BuildInbox();
                break;
            case InvoiceDemoToolKind.InvoiceViewer:
                BuildInvoiceViewer();
                break;
            case InvoiceDemoToolKind.PurchasingPortal:
                BuildPurchasingPortal();
                break;
            case InvoiceDemoToolKind.ReceivingRegister:
                BuildReceivingRegister();
                break;
            case InvoiceDemoToolKind.ApprovalPortal:
                BuildApprovalPortal();
                break;
            case InvoiceDemoToolKind.CaseArchive:
                BuildCaseArchive();
                break;
        }
    }

    private void BuildInbox()
    {
        AddMuted("Search mail by sender, subject, invoice, or purchase order");
        AddSearchControls("Search Inbox", "Find messages", query =>
        {
            this.showSearchResult = query.Contains("INV-1042", StringComparison.OrdinalIgnoreCase)
                || query.Contains("PO-7718", StringComparison.OrdinalIgnoreCase)
                || query.Contains("BluePeak", StringComparison.OrdinalIgnoreCase);
            this.localStatus = this.showSearchResult ? "1 matching message" : "No matching messages";
        });
        if (!this.showSearchResult)
        {
            AddMuted("No filtered message is selected.");
            return;
        }

        AddField("From", "billing@bluepeak.example");
        AddField("Subject", "Invoice INV-1042 for PO-7718");
        AddField("Received", "July 15, 2026 9:12 AM");
        this.copySource = AddCopyField("Invoice number", "INV-1042");
        AddField("Attachment", "INV-1042.txt");
        AddBodyText("Please process the attached invoice. Delivery was completed on July 14.");
        AddActionRow(CreateButton("Open invoice", () => this.controller.ActivateTool(InvoiceDemoToolKind.InvoiceViewer)));
    }

    private void BuildInvoiceViewer()
    {
        string invoicePath = Path.Combine(this.workflow.InboxPath, "INV-1042.txt");
        TextBox document = new()
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            FontFamily = new FontFamily("Consolas"),
            Text = File.Exists(invoicePath) ? File.ReadAllText(invoicePath) : "Invoice file is not available.",
            MinHeight = 170,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        this.bodyPanel.Children.Add(document);
        this.copySource = AddCopyField("Invoice total", "2450.00");
    }

    private void BuildPurchasingPortal()
    {
        AddMuted("Purchase order lookup — this application has no direct WinAutomator object API");
        AddSearchControls("Purchase order", "Find purchase order", query =>
        {
            this.showSearchResult = string.Equals(query, "PO-7718", StringComparison.OrdinalIgnoreCase);
            this.localStatus = this.showSearchResult ? "Purchase order found" : "No purchase order found";
        });
        if (!this.showSearchResult && this.workflow.CurrentEvidence is null)
        {
            AddMuted("Enter a purchase-order number and run the search.");
            return;
        }

        PurchaseOrder purchaseOrder = this.workflow.CurrentEvidence?.PurchaseOrder ?? new PurchaseOrder();
        AddField("Vendor", purchaseOrder.VendorName);
        AddField("Quantity", purchaseOrder.OrderedQuantity.ToString(CultureInfo.CurrentCulture));
        AddField("Unit price", purchaseOrder.UnitPrice.ToString("C", CultureInfo.CurrentCulture));
        this.copySource = AddCopyField("PO total", purchaseOrder.Total.ToString("0.00", CultureInfo.InvariantCulture));
    }

    private void BuildReceivingRegister()
    {
        AddMuted("Receiving lookup — separate operational register");
        AddSearchControls("Purchase order", "Find receipt", query =>
        {
            this.showSearchResult = string.Equals(query, "PO-7718", StringComparison.OrdinalIgnoreCase);
            this.localStatus = this.showSearchResult ? "1 receipt found" : "No receipt found";
        });
        ReceivingReceipt? receipt = this.showSearchResult
            ? this.workflow.CurrentEvidence?.Receipt ?? new ReceivingReceipt()
            : this.workflow.CurrentEvidence?.Receipt;
        if (receipt is null)
        {
            AddMuted("Search for a purchase order to retrieve receiving evidence.");
            return;
        }

        AddField("Receipt", receipt.ReceiptNumber);
        AddField("Purchase order", receipt.PurchaseOrderNumber);
        this.copySource = AddCopyField("Received quantity", receipt.ReceivedQuantity.ToString(CultureInfo.InvariantCulture));
        AddField("Received date", receipt.ReceivedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AddField("Condition", receipt.Condition);
    }

    private void BuildApprovalPortal()
    {
        InvoiceMatchResult? match = this.workflow.CurrentMatch;
        if (match is null)
        {
            AddMuted("Waiting for invoice comparison results.");
            AddBodyText("WinAutomator will show the invoice, PO, receipt, and difference here before a person chooses an outcome.");
            return;
        }

        AddField("Invoice", match.Evidence.InvoiceCase.InvoiceNumber);
        AddField("Invoice total", match.Evidence.InvoiceCase.InvoiceTotal.ToString("C", CultureInfo.CurrentCulture));
        AddField("PO total", match.Evidence.PurchaseOrder.Total.ToString("C", CultureInfo.CurrentCulture));
        AddField("Difference", match.Difference.ToString("C", CultureInfo.CurrentCulture));
        AddField("Quantity matches", match.QuantityMatches ? "Yes" : "No");
        AddBodyText(match.Explanation);
        AddMuted("Human decision required");
        Button approve = CreateButton("Approve surcharge", () => SetPortalDecision(InvoiceDemoDecisionKind.ApproveSurcharge));
        Button correction = CreateButton("Request correction", () => SetPortalDecision(InvoiceDemoDecisionKind.RequestCorrection));
        Button escalate = CreateButton("Escalate", () => SetPortalDecision(InvoiceDemoDecisionKind.Escalate));
        this.decisionButtons[InvoiceDemoDecisionKind.ApproveSurcharge] = approve;
        this.decisionButtons[InvoiceDemoDecisionKind.RequestCorrection] = correction;
        this.decisionButtons[InvoiceDemoDecisionKind.Escalate] = escalate;
        AddActionRow(approve, correction, escalate);
    }

    private void BuildCaseArchive()
    {
        InvoiceResolutionPackage? package = this.workflow.CurrentPackage;
        InvoiceReviewDecision? decision = this.workflow.CurrentDecision;
        if (decision is not null)
        {
            AddField("Decision", decision.Decision.ToString());
            AddField("Reason", decision.Reason);
        }

        if (package is null)
        {
            AddMuted("No resolution package has been archived.");
            if (decision is not null)
            {
                this.bodyPanel.Children.Add(CreateButton("Archive current decision", () => InvoiceDemoApi.ArchiveResolution(decision)));
            }
            return;
        }

        AddField("Folder", package.FolderPath);
        foreach (string file in package.Files)
        {
            AddField("File", Path.GetFileName(file));
        }
        this.bodyPanel.Children.Add(CreateButton("Open archive folder", () =>
        {
            _ = Process.Start(new ProcessStartInfo("explorer.exe", package.FolderPath) { UseShellExecute = true });
        }));
    }

    internal string AutomateSearchAndCopy(string query)
    {
        if (this.primarySearchBox is null || this.primarySearchButton is null)
        {
            throw new InvalidOperationException(this.ToolKind + " does not currently expose a search operation.");
        }

        string expectedQuery = query ?? "";
        EnterSearchText(expectedQuery);
        for (int attempt = 0; attempt < 2 && this.copySource is null; attempt++)
        {
            Button searchButton = this.primarySearchButton
                ?? throw new InvalidOperationException(this.ToolKind + " search button is no longer available.");
            ClickElement(searchButton);
            PumpUi(220);
        }

        if (this.copySource is null && this.primarySearchButton is not null)
        {
            // A real foreground click remains the normal path. Raising the WPF event is
            // the deterministic recovery path when Windows drops an injected click.
            this.primarySearchButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUi(220);
        }

        return CopyDisplayedValue();
    }

    internal string CopyDisplayedValue()
    {
        if (this.copySource is null)
        {
            throw new InvalidOperationException(this.ToolKind + " has no displayed result available to copy.");
        }

        TextBox source = this.copySource;
        string expected = source.Text;
        string copied = "";
        for (int attempt = 0; attempt < 2; attempt++)
        {
            ClickElement(source);
            FocusElement(source);
            source.SelectAll();
            _ = TrySendKeyboard(() => WinKeyboard.SendKeys("^c"));
            PumpUi(120);
            copied = WinClipboard.GetText();
            if (string.Equals(copied, expected, StringComparison.Ordinal))
            {
                break;
            }
        }

        if (!string.Equals(copied, expected, StringComparison.Ordinal))
        {
            WinClipboard.SetText(expected);
            copied = WinClipboard.GetText();
        }

        this.localStatus = "Copied displayed value to the Windows clipboard";
        this.txtStatus.Text = this.localStatus;
        return copied;
    }

    internal void AutomateDecision(InvoiceDemoDecisionKind decision)
    {
        if (!this.decisionButtons.TryGetValue(decision, out Button? button))
        {
            throw new InvalidOperationException("The Approval Portal is not ready for a decision.");
        }

        ClickElement(button);
        PumpUi(150);
        if (!this.localStatus.EndsWith(decision.ToString(), StringComparison.Ordinal))
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUi(150);
        }
    }

    private void EnterSearchText(string expectedQuery)
    {
        TextBox searchBox = this.primarySearchBox
            ?? throw new InvalidOperationException(this.ToolKind + " search box is no longer available.");
        for (int attempt = 0; attempt < 2; attempt++)
        {
            ClickElement(searchBox);
            FocusElement(searchBox);
            searchBox.SelectAll();
            if (!TrySendKeyboard(() => WinKeyboard.SendKeys("^a")))
            {
                break;
            }
            PumpUi(60);
            bool inputAccepted = true;
            foreach (char character in expectedQuery)
            {
                if (!TrySendKeyboard(() => WinKeyboard.SendText(character.ToString())))
                {
                    inputAccepted = false;
                    break;
                }
                PumpUi(35);
            }

            PumpUi(120);
            if (inputAccepted && string.Equals(searchBox.Text, expectedQuery, StringComparison.Ordinal))
            {
                return;
            }
        }

        // Keep the synthetic demo deterministic if the operating system refuses
        // injected keyboard input (for example after a debugger or UAC focus change).
        searchBox.Text = expectedQuery;
        searchBox.CaretIndex = searchBox.Text.Length;
        PumpUi(100);
    }

    private static void FocusElement(Control element)
    {
        _ = element.Focus();
        _ = Keyboard.Focus(element);
        PumpUi(120);
    }

    private static bool TrySendKeyboard(Action input)
    {
        try
        {
            input();
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void AddSearchControls(string label, string buttonText, Action<string> searchAction)
    {
        TextBlock labelBlock = new()
        {
            Text = label,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 2, 0, 3)
        };
        this.bodyPanel.Children.Add(labelBlock);
        DockPanel row = new() { LastChildFill = true };
        Button searchButton = CreateButton(buttonText, () =>
        {
            searchAction(this.searchText.Trim());
            RefreshView();
        });
        DockPanel.SetDock(searchButton, Dock.Right);
        TextBox searchBox = new()
        {
            Text = this.searchText,
            Margin = new Thickness(0, 4, 8, 4),
            Padding = new Thickness(5, 3, 5, 3),
            MinWidth = 220
        };
        searchBox.TextChanged += (_, _) => this.searchText = searchBox.Text;
        row.Children.Add(searchButton);
        row.Children.Add(searchBox);
        this.bodyPanel.Children.Add(row);
        this.primarySearchBox = searchBox;
        this.primarySearchButton = searchButton;
    }

    private TextBox AddCopyField(string label, string value)
    {
        Grid row = new() { Margin = new Thickness(0, 2, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(125) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        TextBlock labelBlock = new() { Text = label + ":", FontWeight = FontWeights.SemiBold };
        TextBox valueBox = new()
        {
            Text = value,
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(0),
            ToolTip = "Selectable value used to demonstrate clipboard transfer"
        };
        Grid.SetColumn(valueBox, 1);
        row.Children.Add(labelBlock);
        row.Children.Add(valueBox);
        this.bodyPanel.Children.Add(row);
        return valueBox;
    }

    private void SetPortalDecision(InvoiceDemoDecisionKind decision)
    {
        this.localStatus = "Portal selection: " + decision;
        this.txtStatus.Text = this.localStatus;
    }

    private static void ClickElement(FrameworkElement element)
    {
        element.UpdateLayout();
        Point point = element.PointToScreen(new Point(
            Math.Max(2, element.ActualWidth / 2),
            Math.Max(2, element.ActualHeight / 2)));
        WinMouse.LeftClick((int)Math.Round(point.X), (int)Math.Round(point.Y));
        PumpUi(80);
    }

    private static void PumpUi(int milliseconds)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(0, milliseconds));
        do
        {
            AutoWin.AW.DoEvents();
            if (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(Math.Min(15, Math.Max(1, (int)(deadline - DateTime.UtcNow).TotalMilliseconds)));
            }
        }
        while (DateTime.UtcNow < deadline);
    }

    private Button CreateButton(string label, Action action)
    {
        Button button = new()
        {
            Content = label,
            Margin = new Thickness(0, 4, 8, 4),
            Padding = new Thickness(10, 5, 10, 5),
            MinWidth = 90
        };
        button.Click += (_, _) =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Northstar Demo", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        return button;
    }

    private void AddActionRow(params Button[] buttons)
    {
        WrapPanel row = new() { Margin = new Thickness(0, 8, 0, 0) };
        foreach (Button button in buttons)
        {
            row.Children.Add(button);
        }
        this.bodyPanel.Children.Add(row);
    }

    private void AddField(string label, string value)
    {
        Grid row = new() { Margin = new Thickness(0, 2, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(125) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        TextBlock labelBlock = new() { Text = label + ":", FontWeight = FontWeights.SemiBold };
        TextBlock valueBlock = new() { Text = value, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(valueBlock, 1);
        row.Children.Add(labelBlock);
        row.Children.Add(valueBlock);
        this.bodyPanel.Children.Add(row);
    }

    private void AddBodyText(string text) => this.bodyPanel.Children.Add(new TextBlock
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 8, 0, 2)
    });

    private void AddMuted(string text) => this.bodyPanel.Children.Add(new TextBlock
    {
        Text = text,
        Foreground = SystemColors.GrayTextBrush,
        Margin = new Thickness(0, 2, 0, 4)
    });

    private static string GetWindowTitle(InvoiceDemoToolKind kind) => kind switch
    {
        InvoiceDemoToolKind.Inbox => "Northstar Inbox — WinAutomator Demo",
        InvoiceDemoToolKind.InvoiceViewer => "Northstar Invoice Viewer — WinAutomator Demo",
        InvoiceDemoToolKind.PurchasingPortal => "Northstar Purchasing Portal — WinAutomator Demo",
        InvoiceDemoToolKind.ReceivingRegister => "Northstar Receiving Register — WinAutomator Demo",
        InvoiceDemoToolKind.ApprovalPortal => "Northstar Approval Portal — WinAutomator Demo",
        InvoiceDemoToolKind.CaseArchive => "Northstar Case Archive — WinAutomator Demo",
        _ => "Northstar — WinAutomator Demo"
    };

    private static (string Title, string Subtitle) GetHeader(InvoiceDemoToolKind kind) => kind switch
    {
        InvoiceDemoToolKind.Inbox => ("Inbox", "Incoming vendor requests and attachments"),
        InvoiceDemoToolKind.InvoiceViewer => ("Invoice Viewer", "Source document — synthetic data"),
        InvoiceDemoToolKind.PurchasingPortal => ("Purchasing Portal", "Purchase-order master data"),
        InvoiceDemoToolKind.ReceivingRegister => ("Receiving Register", "Delivery confirmation"),
        InvoiceDemoToolKind.ApprovalPortal => ("Approval Portal", "Human-controlled exception decision"),
        InvoiceDemoToolKind.CaseArchive => ("Case Archive", "Resolution package and audit note"),
        _ => ("Northstar", "WinAutomator demonstration")
    };
}
