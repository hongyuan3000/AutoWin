using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeExportOptionsSelection
{
    public ReflectionScriptCSharpGenerationMode GenerationMode { get; init; }

    public string Namespace { get; init; } = "";

    public string ClassName { get; init; } = "";

    public string PackageRoot { get; init; } = "";

    public string PackageName { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeExportMemberPreview
{
    public string ExtensionMemberKey { get; init; } = "";

    public string Role { get; init; } = "";

    public string Kind { get; init; } = "";

    public string IdentityText { get; init; } = "";

    public string Signature { get; init; } = "";
}

public partial class WinReflectionScriptPrototypeExportOptions : Window
{
    private readonly string inheritedClassName;
    private readonly string inheritedNamespace;
    private readonly string currentClassName;
    private readonly string currentNamespace;
    private readonly string hostIdShort;
    private bool initialized;
    private bool updatingDefaults;
    private bool packageNameEdited;

    public WinReflectionScriptPrototypeExportOptions(
        string dataTypeName,
        string hostIdShort,
        string inheritedClassName,
        string inheritedNamespace,
        string currentClassName,
        string currentNamespace,
        string defaultPackageRoot,
        IReadOnlyList<ReflectionScriptPrototypeExportMemberPreview> members)
    {
        InitializeComponent();
        this.hostIdShort = string.IsNullOrWhiteSpace(hostIdShort) ? "prototype" : hostIdShort;
        this.inheritedClassName = inheritedClassName ?? "PrototypeEvolved";
        this.inheritedNamespace = inheritedNamespace ?? "AutoWin.Generated";
        this.currentClassName = currentClassName ?? "Prototype";
        this.currentNamespace = currentNamespace ?? "";
        this.txtPackageRoot.Text = defaultPackageRoot ?? "";
        this.gridMembers.ItemsSource = members ?? [];

        int generatedCount = members?.Count(member => string.Equals(member.Role, "Generated", StringComparison.Ordinal)) ?? 0;
        int inventoryCount = members?.Count(member => string.Equals(member.Role, "Inventory", StringComparison.Ordinal)) ?? 0;
        this.blockSummary.Text = "Data type: " + (string.IsNullOrWhiteSpace(dataTypeName) ? "unknown" : dataTypeName)
            + " | generated main forks: " + generatedCount
            + " | inventory-only forks/members: " + inventoryCount
            + " | full script inventory: " + (members?.Count ?? 0);

        this.initialized = true;
        this.radioInherited.IsChecked = true;
        ApplyModeDefaults();
    }

    public ReflectionScriptPrototypeExportOptionsSelection Selection { get; private set; }

    private void GenerationMode_Checked(object sender, RoutedEventArgs e)
    {
        if (this.initialized)
        {
            ApplyModeDefaults();
        }
    }

    private void ApplyModeDefaults()
    {
        this.updatingDefaults = true;
        if (this.radioExtendCurrent.IsChecked == true)
        {
            this.txtClassName.Text = this.currentClassName;
            this.txtNamespace.Text = this.currentNamespace;
        }
        else
        {
            this.txtClassName.Text = this.inheritedClassName;
            this.txtNamespace.Text = this.inheritedNamespace;
        }

        this.txtPackageName.Text = BuildDefaultPackageName(this.txtClassName.Text, this.hostIdShort);
        this.packageNameEdited = false;
        this.updatingDefaults = false;
    }

    private void txtClassName_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (!this.initialized || this.updatingDefaults || this.packageNameEdited)
        {
            return;
        }

        this.updatingDefaults = true;
        this.txtPackageName.Text = BuildDefaultPackageName(this.txtClassName.Text, this.hostIdShort);
        this.updatingDefaults = false;
    }

    private void txtPackageName_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (this.initialized && !this.updatingDefaults)
        {
            this.packageNameEdited = true;
        }
    }

    private void bttnBrowse_Click(object sender, RoutedEventArgs e)
    {
        using System.Windows.Forms.FolderBrowserDialog dialog = new()
        {
            Description = "Choose a folder for AutoWin prototype packages.",
            UseDescriptionForTitle = true,
            SelectedPath = this.txtPackageRoot.Text
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            this.txtPackageRoot.Text = dialog.SelectedPath;
        }
    }

    private void bttnExport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string className = (this.txtClassName.Text ?? "").Trim();
            string namespaceName = (this.txtNamespace.Text ?? "").Trim();
            string packageRoot = (this.txtPackageRoot.Text ?? "").Trim();
            string packageName = (this.txtPackageName.Text ?? "").Trim();
            List<string> errors = [];
            if (string.IsNullOrWhiteSpace(className) || !IsValidCSharpIdentifier(className))
            {
                errors.Add("Class name must be a valid C# identifier.");
            }

            if (!string.IsNullOrWhiteSpace(namespaceName)
                && namespaceName.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(part => !IsValidCSharpIdentifier(part)))
            {
                errors.Add("Namespace must contain valid C# identifier parts.");
            }

            if (string.IsNullOrWhiteSpace(packageRoot))
            {
                errors.Add("Package root is required.");
            }

            if (string.IsNullOrWhiteSpace(packageName))
            {
                errors.Add("Package name is required.");
            }

            if (errors.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, errors), this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Directory.CreateDirectory(packageRoot);
            this.Selection = new ReflectionScriptPrototypeExportOptionsSelection
            {
                GenerationMode = this.radioExtendCurrent.IsChecked == true
                    ? ReflectionScriptCSharpGenerationMode.ExtendCurrentClass
                    : ReflectionScriptCSharpGenerationMode.InheritedClass,
                Namespace = namespaceName,
                ClassName = className,
                PackageRoot = packageRoot,
                PackageName = packageName
            };
            this.DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show(this, ex.Message, this.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string BuildDefaultPackageName(string className, string hostIdShort)
    {
        string name = string.IsNullOrWhiteSpace(className) ? "Prototype" : className.Trim();
        string hash = string.IsNullOrWhiteSpace(hostIdShort) ? "prototype" : hostIdShort;
        return name.EndsWith("__" + hash, StringComparison.Ordinal)
            ? name
            : name + "__" + hash;
    }

    private static bool IsValidCSharpIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string text = value.Trim();
        if (!IsIdentifierStart(text[0]))
        {
            return false;
        }

        for (int i = 1; i < text.Length; i++)
        {
            if (!IsIdentifierPart(text[i]))
            {
                return false;
            }
        }

        return !IsCSharpKeyword(text);
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static bool IsCSharpKeyword(string identifier)
    {
        return identifier is "abstract" or "as" or "base" or "bool" or "break" or "byte" or "case"
            or "catch" or "char" or "checked" or "class" or "const" or "continue" or "decimal"
            or "default" or "delegate" or "do" or "double" or "else" or "enum" or "event"
            or "explicit" or "extern" or "false" or "finally" or "fixed" or "float" or "for"
            or "foreach" or "goto" or "if" or "implicit" or "in" or "int" or "interface"
            or "internal" or "is" or "lock" or "long" or "namespace" or "new" or "null"
            or "object" or "operator" or "out" or "override" or "params" or "private"
            or "protected" or "public" or "readonly" or "ref" or "return" or "sbyte"
            or "sealed" or "short" or "sizeof" or "stackalloc" or "static" or "string"
            or "struct" or "switch" or "this" or "throw" or "true" or "try" or "typeof"
            or "uint" or "ulong" or "unchecked" or "unsafe" or "ushort" or "using"
            or "virtual" or "void" or "volatile" or "while";
    }
}
