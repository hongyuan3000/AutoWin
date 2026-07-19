using System;
using System.Windows;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptAiProposalEditor : Window
{
    private readonly DynHost host;
    private readonly ReflectionScriptContext context;
    private readonly ReflectionScriptAiProposalService proposalService;
    private ReflectionScriptAiProposalPreview currentPreview;

    public WinReflectionScriptAiProposalEditor(
        DynHost host,
        ReflectionScriptContext context,
        ReflectionScriptAiProposalService proposalService = null)
    {
        InitializeComponent();
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        this.context = context ?? new ReflectionScriptContext(host);
        this.proposalService = proposalService ?? new ReflectionScriptAiProposalService();
        this.txtProposalJson.Text = CreateTemplateJson();
        ValidateProposal();
    }

    public bool DidApplyProposal { get; private set; }

    private void bttnTemplate_Click(object sender, RoutedEventArgs e)
    {
        this.txtProposalJson.Text = CreateTemplateJson();
        ValidateProposal();
        this.blockStatus.Text = "Proposal template restored.";
    }

    private void bttnValidate_Click(object sender, RoutedEventArgs e)
    {
        ValidateProposal();
    }

    private void bttnApply_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ValidateProposal();
            if (this.currentPreview is null || !this.currentPreview.IsValid)
            {
                this.blockStatus.Text = "Fix proposal errors before applying.";
                return;
            }

            ReflectionScriptAiProposalApplyResult result = this.proposalService.Apply(this.host, this.context, this.currentPreview);
            this.DidApplyProposal = true;
            this.blockStatus.Text = "Applied proposal members: " + result.AppliedCount + ".";
            ValidateProposal();
        }
        catch (Exception ex)
        {
            this.blockStatus.Text = "Error: " + ex.Message;
        }
    }

    private void ValidateProposal()
    {
        try
        {
            this.currentPreview = this.proposalService.Preview(this.host, this.context, this.txtProposalJson.Text);
            this.txtPreview.Text = this.currentPreview.ToDisplayText();
            this.blockStatus.Text = this.currentPreview.IsValid
                ? "Proposal is valid."
                : "Proposal has errors.";
        }
        catch (Exception ex)
        {
            this.currentPreview = null;
            this.txtPreview.Text = "";
            this.blockStatus.Text = "Error: " + ex.Message;
        }
    }

    private static string CreateTemplateJson()
    {
        return """
            {
              "members": [
                {
                  "name": "formatGreeting_11111111111111111111111111111111",
                  "kind": "Property",
                  "returnType": "string",
                  "parameters": [],
                  "source": "return this.ToString()",
                  "summary": "Describe what this member does.",
                  "usage": "return host.formatGreeting_11111111111111111111111111111111",
                  "notes": "Generated proposal; review before applying.",
                  "dependencies": [],
                  "peerShare": false
                }
              ]
            }
            """;
    }
}
