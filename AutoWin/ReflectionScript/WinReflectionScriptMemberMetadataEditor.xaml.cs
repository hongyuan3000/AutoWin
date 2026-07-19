using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace AutoWin.ReflectionScript;

public partial class WinReflectionScriptMemberMetadataEditor : Window
{
    private static readonly JsonSerializerOptions AttributeJsonOptions = new()
    {
        WriteIndented = true
    };

    public WinReflectionScriptMemberMetadataEditor(ReflectionScriptMemberMetadataEditModel model)
    {
        InitializeComponent();
        this.Model = model ?? throw new ArgumentNullException(nameof(model));
        this.TypeHints = CreateTypeHints();
        this.DataContext = this;
        this.comboKind.ItemsSource = Enum.GetValues(typeof(ReflectionScriptEditableMemberKind));
        UpdateKindUi();
        RefreshIdentityUi();
    }

    public ReflectionScriptMemberMetadataEditModel Model { get; }

    public IReadOnlyList<string> TypeHints { get; }

    private static IReadOnlyList<string> CreateTypeHints()
    {
        List<string> hints = new();
        hints.AddRange(ReflectionScriptTypeCatalog.Aliases.Select(alias => alias.Alias));
        hints.Add("List<string>");
        hints.Add("List<int>");
        hints.Add("Dictionary<string, object>");
        hints.AddRange(RuntimeAssemblyCatalog.GetLoadableTypes()
            .Where(type => type.IsVisible && !type.ContainsGenericParameters)
            .Select(type => type.FullName ?? type.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name)));
        return hints
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void comboKind_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateKindUi();
    }

    private void checkStoredProperty_Changed(object sender, RoutedEventArgs e)
    {
        UpdateKindUi();
    }

    private void textName_TextChanged(object sender, TextChangedEventArgs e)
    {
        SyncNameFromEditor();
        RefreshIdentityUi();
    }

    private void SyncNameFromEditor()
    {
        if (this.textName is not null)
        {
            this.Model.Name = this.textName.Text ?? "";
        }
    }

    private void RefreshIdentityUi()
    {
        ReflectionScriptExtensionMemberEditorService.UpdateIdentityMetadata(this.Model);
        if (this.textIdentity is not null)
        {
            this.textIdentity.Text = this.Model.IdentityDisplayText;
        }
    }

    private void UpdateIdentityUi()
    {
        SyncNameFromEditor();
        RefreshIdentityUi();
    }

    private void bttnAddParameter_Click(object sender, RoutedEventArgs e)
    {
        this.Model.Parameters.Add(new ReflectionScriptParameterEditModel
        {
            Name = "arg" + (this.Model.Parameters.Count + 1),
            TypeName = "object"
        });
    }

    private void bttnRemoveParameter_Click(object sender, RoutedEventArgs e)
    {
        if (this.gridParameters.SelectedItem is ReflectionScriptParameterEditModel parameter)
        {
            this.Model.Parameters.Remove(parameter);
        }
    }

    private void bttnAddDisplayAttribute_Click(object sender, RoutedEventArgs e)
    {
        AddAdditionalAttributePreset("""
            {
              "type": "DisplayMemberDyn",
              "properties": {
                "DisplayName": "",
                "DisplayOrder": 0,
                "Tooltip": ""
              }
            }
            """);
    }

    private void bttnAddPeerAccessibleAttribute_Click(object sender, RoutedEventArgs e)
    {
        AddAdditionalAttributePreset("""
            {
              "type": "PeerAccessibleDyn"
            }
            """);
    }

    private void bttnAddBudgetAttribute_Click(object sender, RoutedEventArgs e)
    {
        AddAdditionalAttributePreset("""
            {
              "type": "ReflectionScriptExecutionBudgetDyn",
              "properties": {
                "MaxRunTimeMilliseconds": 5000,
                "MaxInstructionCount": 10000,
                "AllowUserPrompt": false,
                "CapsLockSuspension": false
              }
            }
            """);
    }

    private void bttnAddInlineActionAttribute_Click(object sender, RoutedEventArgs e)
    {
        AddAdditionalAttributePreset("""
            {
              "type": "InlineActionDyn",
              "properties": {
                "DisplayName": "",
                "ToolTip": ""
              }
            }
            """);
    }

    private void bttnValidateAttributes_Click(object sender, RoutedEventArgs e)
    {
        UpdateAdditionalAttributesTextFromEditor();
        ReflectionScriptExtensionMemberEditorService service = new();
        if (service.TryValidateAdditionalAttributes(this.Model, out string errorMessage))
        {
            MessageBox.Show(this, "DynAttributes JSON is valid.", this.Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MessageBox.Show(this, "DynAttributes JSON error: " + errorMessage, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void bttnShowAttributeTypes_Click(object sender, RoutedEventArgs e)
    {
        ReflectionScriptExtensionMemberEditorService service = new();
        TextBox textBox = new()
        {
            IsReadOnly = true,
            Text = service.CreateAdditionalAttributeCatalogText(),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(8)
        };

        Window catalogWindow = new()
        {
            Title = "DynAttribute Types",
            Owner = this,
            Width = 820,
            Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = textBox
        };
        catalogWindow.ShowDialog();
    }

    private void bttnOk_Click(object sender, RoutedEventArgs e)
    {
        SyncNameFromEditor();
        UpdateAdditionalAttributesTextFromEditor();
        if (string.IsNullOrWhiteSpace(this.Model.Name))
        {
            MessageBox.Show(this, "Member name is required.", this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ReflectionScriptExtensionMemberEditorService service = new();
        if (!service.TryValidateMemberIdentity(this.Model, out string identityErrorMessage))
        {
            MessageBox.Show(this, identityErrorMessage, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!ReflectionScriptTypeCatalog.TryResolveTypeName(this.Model.ReturnTypeName, out _))
        {
            MessageBox.Show(this, "Return type not found: " + this.Model.ReturnTypeName, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!service.TryValidateAdditionalAttributes(this.Model, out string attributeErrorMessage))
        {
            MessageBox.Show(this, "DynAttributes JSON error: " + attributeErrorMessage, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (this.Model.Kind == ReflectionScriptEditableMemberKind.Method)
        {
            if (!service.TryValidateMethodParameters(this.Model, out string parameterErrorMessage))
            {
                MessageBox.Show(this, parameterErrorMessage, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        string[] unselectedDetectedDependencies = this.Model.Dependencies
            .Where(dependency => dependency.IsDetected && !dependency.IsSelected)
            .Select(dependency => dependency.Name)
            .ToArray();
        if (unselectedDetectedDependencies.Length > 0)
        {
            MessageBoxResult result = MessageBox.Show(
                this,
                "Detected dependencies are not selected: "
                    + string.Join(", ", unselectedDetectedDependencies)
                    + Environment.NewLine
                    + "Save anyway?",
                this.Title,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }
        }

        this.DialogResult = true;
    }

    private void UpdateKindUi()
    {
        if (this.groupParameters is null)
        {
            return;
        }

        if (this.Model.Kind == ReflectionScriptEditableMemberKind.Method)
        {
            this.Model.IsStoredProperty = false;
            if (this.checkStoredProperty is not null)
            {
                this.checkStoredProperty.IsChecked = false;
            }
        }

        this.groupParameters.Visibility = this.Model.Kind == ReflectionScriptEditableMemberKind.Method
            ? Visibility.Visible
            : Visibility.Collapsed;
        this.groupStoredProperty.Visibility = this.Model.Kind == ReflectionScriptEditableMemberKind.Property && this.Model.IsStoredProperty
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void AddAdditionalAttributePreset(string presetJson)
    {
        try
        {
            JsonNode preset = JsonNode.Parse(presetJson)
                ?? throw new InvalidOperationException("DynAttribute preset is empty.");
            JsonArray attributes = CreateAdditionalAttributeArray();
            attributes.Add(preset);
            this.Model.AdditionalAttributesText = attributes.ToJsonString(AttributeJsonOptions);
            this.textAdditionalAttributes.Text = this.Model.AdditionalAttributesText;
            this.textAdditionalAttributes.Focus();
            this.textAdditionalAttributes.CaretIndex = this.textAdditionalAttributes.Text.Length;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            MessageBox.Show(this, "Could not add DynAttribute preset: " + ex.Message, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateAdditionalAttributesTextFromEditor()
    {
        if (this.textAdditionalAttributes is not null)
        {
            this.Model.AdditionalAttributesText = this.textAdditionalAttributes.Text;
        }
    }

    private JsonArray CreateAdditionalAttributeArray()
    {
        string text = this.textAdditionalAttributes?.Text ?? this.Model.AdditionalAttributesText;
        if (string.IsNullOrWhiteSpace(text))
        {
            return new JsonArray();
        }

        JsonNode existing = JsonNode.Parse(text)
            ?? throw new InvalidOperationException("DynAttributes JSON is empty.");
        if (existing is JsonArray array)
        {
            return array;
        }

        return new JsonArray(existing);
    }
}
