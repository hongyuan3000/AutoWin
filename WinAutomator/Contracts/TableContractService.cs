namespace WinAutomator.Contracts;

using System.Collections;
using AutoWin;

public static class TableContractService
{
    public static IReadOnlyList<Type> GetAvailableTypes()
        => RuntimeAssemblyCatalog.GetLoadableTypes()
            .Where(type => typeof(ITableExtractedRow).IsAssignableFrom(type))
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .Where(type => type.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static object TransformAll(string contractTypeName, ExtractedTable table)
    {
        Type type = RuntimeAssemblyCatalog.FindType(contractTypeName)
            ?? throw new InvalidOperationException("Table contract type was not found: " + contractTypeName);
        return TransformAll(type, table);
    }

    public static object TransformAll(Type contractType, ExtractedTable table)
    {
        ArgumentNullException.ThrowIfNull(contractType);
        ArgumentNullException.ThrowIfNull(table);
        ITableExtractedRow transformer = CreateTransformer(contractType);
        table.Normalize();
        TableContractOptions options = transformer.Options ?? new TableContractOptions();
        table.RequireColumns(options.RequiredColumns);
        IList results = CreateTypedList(transformer.ResultType);
        foreach (ExtractedTableRow row in table.Rows)
        {
            object result;
            try
            {
                result = transformer.Transform(row);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Table contract " + contractType.FullName + " failed on row " + (row.Index + 1) + ": " + ex.Message,
                    ex);
            }

            if (!transformer.ResultType.IsInstanceOfType(result))
            {
                throw new InvalidOperationException(
                    "Table contract " + contractType.FullName + " returned "
                    + (result?.GetType().FullName ?? "null") + " instead of " + transformer.ResultType.FullName + ".");
            }

            results.Add(result);
        }

        return results;
    }

    public static object TransformTextAll(string contractTypeName, string text)
    {
        Type type = RuntimeAssemblyCatalog.FindType(contractTypeName)
            ?? throw new InvalidOperationException("Table contract type was not found: " + contractTypeName);
        return TransformTextAll(type, text);
    }

    public static object TransformTextAll(Type contractType, string text)
    {
        ITableExtractedRow transformer = CreateTransformer(contractType);
        ExtractedTable table = TableTextParser.Parse(text, transformer.Options?.Text);
        return TransformAll(contractType, table);
    }

    private static ITableExtractedRow CreateTransformer(Type contractType)
    {
        if (!typeof(ITableExtractedRow).IsAssignableFrom(contractType))
        {
            throw new InvalidOperationException(
                contractType.FullName + " does not implement " + typeof(ITableExtractedRow).FullName + ".");
        }

        return Activator.CreateInstance(contractType) as ITableExtractedRow
            ?? throw new InvalidOperationException(
                "Table contract type must have a public parameterless constructor: " + contractType.FullName);
    }

    private static IList CreateTypedList(Type resultType)
    {
        Type listType = typeof(List<>).MakeGenericType(resultType);
        return (IList)(Activator.CreateInstance(listType)
            ?? throw new InvalidOperationException("Could not create result list for " + resultType.FullName + "."));
    }
}
