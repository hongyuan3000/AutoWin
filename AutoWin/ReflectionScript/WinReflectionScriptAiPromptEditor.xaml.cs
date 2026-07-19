using System;
using System.Windows;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptAiPromptEditor : Window
{
    private readonly ReflectionScriptAiPromptService promptService;
    private readonly Func<ReflectionScriptAiPromptRequest> requestFactory;
    private ReflectionScriptAiPromptRequest currentRequest;

    public WinReflectionScriptAiPromptEditor(
        ReflectionScriptAiPromptService promptService,
        Func<ReflectionScriptAiPromptRequest> requestFactory)
    {
        InitializeComponent();
        this.promptService = promptService ?? throw new ArgumentNullException(nameof(promptService));
        this.requestFactory = requestFactory ?? throw new ArgumentNullException(nameof(requestFactory));
        RefreshContext();
    }

    public bool DidChangeGoal { get; private set; }

    public bool DidApplyProposal { get; private set; }

    private void bttnRefresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshContext();
    }

    private void bttnGoal_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptAiPromptRequest request = this.currentRequest ?? CreateRequestWithManualOption(this.requestFactory());
            if (request.Host is null)
            {
                this.blockStatus.Text = "No host is available for GoalStatement editing.";
                return;
            }

            WinReflectionScriptGoalStatementEditor goalEditor = new(request.Host)
            {
                Owner = this
            };
            if (goalEditor.ShowDialog() == true)
            {
                this.DidChangeGoal = true;
                RefreshContext();
                this.blockStatus.Text = "Saved goal EM: " + goalEditor.SavedGoal?.Key;
            }
        }
        catch (Exception ex)
        {
            this.blockStatus.Text = "Error: " + ex.Message;
        }
    }

    private void bttnProposal_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptAiPromptRequest request = this.currentRequest ?? CreateRequestWithManualOption(this.requestFactory());
            if (request.Host is null)
            {
                this.blockStatus.Text = "No host is available for proposal import.";
                return;
            }

            WinReflectionScriptAiProposalEditor proposalEditor = new(request.Host, request.Context)
            {
                Owner = this
            };
            if (proposalEditor.ShowDialog() == true || proposalEditor.DidApplyProposal)
            {
                this.DidApplyProposal = proposalEditor.DidApplyProposal;
                RefreshContext();
                this.blockStatus.Text = proposalEditor.DidApplyProposal
                    ? "Applied proposal and refreshed context."
                    : this.blockStatus.Text;
            }
        }
        catch (Exception ex)
        {
            this.blockStatus.Text = "Error: " + ex.Message;
        }
    }

    private void checkIncludeManual_Changed(object sender, RoutedEventArgs e)
    {
        if (this.txtGeneratedContext is not null)
        {
            RefreshContext();
        }
    }

    private void bttnCopy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ReflectionScriptAiPromptRequest request = CreateRequestWithRequirement();
            Clipboard.SetText(this.promptService.BuildPrompt(request));
            this.blockStatus.Text = "AI assistance prompt copied to clipboard.";
        }
        catch (Exception ex)
        {
            this.blockStatus.Text = "Error: " + ex.Message;
        }
    }

    private void RefreshContext()
    {
        try
        {
            this.currentRequest = CreateRequestWithManualOption(this.requestFactory());
            this.txtGeneratedContext.Text = this.promptService.BuildGeneratedContext(this.currentRequest);
            this.blockStatus.Text = "Generated context refreshed.";
        }
        catch (Exception ex)
        {
            this.txtGeneratedContext.Text = "";
            this.blockStatus.Text = "Error: " + ex.Message;
        }
    }

    private ReflectionScriptAiPromptRequest CreateRequestWithRequirement()
    {
        ReflectionScriptAiPromptRequest request = this.currentRequest ?? this.requestFactory();
        return new ReflectionScriptAiPromptRequest
        {
            Host = request.Host,
            Context = request.Context,
            CurrentExtensionMemberKey = request.CurrentExtensionMemberKey,
            ScriptSource = request.ScriptSource,
            TestAssignments = request.TestAssignments,
            UserRequirement = this.txtRequirement.Text,
            IncludeManualExcerpt = this.checkIncludeManual.IsChecked == true
        };
    }

    private ReflectionScriptAiPromptRequest CreateRequestWithManualOption(ReflectionScriptAiPromptRequest request)
    {
        return new ReflectionScriptAiPromptRequest
        {
            Host = request.Host,
            Context = request.Context,
            CurrentExtensionMemberKey = request.CurrentExtensionMemberKey,
            ScriptSource = request.ScriptSource,
            TestAssignments = request.TestAssignments,
            UserRequirement = request.UserRequirement,
            IncludeManualExcerpt = this.checkIncludeManual.IsChecked == true
        };
    }
}
