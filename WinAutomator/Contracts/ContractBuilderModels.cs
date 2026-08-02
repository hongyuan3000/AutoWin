namespace WinAutomator.Contracts;

public enum ContractBuilderKind
{
    Simple,
    Regex,
    Table
}

public sealed class ContractPropertyDraft
{
    public bool Include { get; set; } = true;

    public string SourceName { get; set; } = "";

    public string PropertyName { get; set; } = "";

    public string TypeName { get; set; } = "string";

    public bool Nullable { get; set; }

    public bool Required { get; set; } = true;

    public string Samples { get; set; } = "";

    public string Reason { get; set; } = "";
}

public sealed class ContractClassDraft
{
    public ContractBuilderKind Kind { get; set; }

    public string Namespace { get; set; } = "WinAutomator.UserContracts";

    public string ClassName { get; set; } = "NewContract";

    public string Description { get; set; } = "";

    public string RegexPattern { get; set; } = "";

    public TableTextOptions TableTextOptions { get; set; } = new();

    public List<ContractPropertyDraft> Properties { get; set; } = [];
}

public sealed class ContractSourceWriteResult
{
    public bool Success { get; init; }

    public string FilePath { get; init; } = "";

    public string Message { get; init; } = "";
}
