namespace WinAutomator.Contracts;

/// <summary>
/// Non-generic discovery surface for a user contract that maps normalized table rows to workflow values.
/// Browser, text, PDF, and OCR adapters all produce the same ExtractedTable input.
/// </summary>
public interface ITableExtractedRow
{
    Type ResultType { get; }

    TableContractOptions Options { get; }

    object Transform(ExtractedTableRow row);
}

/// <summary>
/// Typed table-row mapping implemented by user contract classes.
/// </summary>
public interface ITableExtractedRow<out TResult> : ITableExtractedRow
    where TResult : class
{
    new TResult Transform(ExtractedTableRow row);

    Type ITableExtractedRow.ResultType => typeof(TResult);

    object ITableExtractedRow.Transform(ExtractedTableRow row)
        => Transform(row) ?? throw new InvalidOperationException("The table row transformer returned null.");
}
