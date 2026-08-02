namespace WinAutomator.Contracts;

using System.Collections;
using System.Text.RegularExpressions;
using AutoWin;

public static class RegexCapturedTextService
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);

    public static IReadOnlyList<Type> GetAvailableTypes()
        => RuntimeAssemblyCatalog.GetLoadableTypes()
            .Where(type => typeof(IRegexCapturedText).IsAssignableFrom(type))
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .Where(type => type.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static object Transform(string contractTypeName, string text)
    {
        Type type = RuntimeAssemblyCatalog.FindType(contractTypeName)
            ?? throw new InvalidOperationException("Regex contract type was not found: " + contractTypeName);
        return Transform(type, text);
    }

    public static object Transform(Type contractType, string text)
    {
        ArgumentNullException.ThrowIfNull(contractType);
        text ??= "";
        if (!typeof(IRegexCapturedText).IsAssignableFrom(contractType))
        {
            throw new InvalidOperationException(
                contractType.FullName + " does not implement " + typeof(IRegexCapturedText).FullName + ".");
        }

        if (Activator.CreateInstance(contractType) is not IRegexCapturedText transformer)
        {
            throw new InvalidOperationException(
                "Regex contract type must have a public parameterless constructor: " + contractType.FullName);
        }

        if (string.IsNullOrWhiteSpace(transformer.RegexPattern))
        {
            throw new InvalidOperationException("Regex contract type has an empty pattern: " + contractType.FullName);
        }

        Match match;
        try
        {
            match = Regex.Match(
                text,
                transformer.RegexPattern,
                RegexOptions.CultureInvariant,
                MatchTimeout);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException(
                "Regex contract type has an invalid pattern: " + contractType.FullName + ". " + ex.Message,
                ex);
        }
        catch (RegexMatchTimeoutException ex)
        {
            throw new InvalidOperationException(
                "Regex matching timed out for contract type: " + contractType.FullName + ".",
                ex);
        }

        if (!match.Success)
        {
            throw new InvalidOperationException(
                "Text did not match regex contract type " + contractType.FullName + ".");
        }

        object result = transformer.Transform(match);
        if (!transformer.ResultType.IsInstanceOfType(result))
        {
            throw new InvalidOperationException(
                "Regex contract type " + contractType.FullName
                + " returned " + (result?.GetType().FullName ?? "null")
                + " instead of " + transformer.ResultType.FullName + ".");
        }

        return result;
    }

    public static object TransformAll(string contractTypeName, string text, int maximumMatches = 10000)
    {
        Type type = RuntimeAssemblyCatalog.FindType(contractTypeName)
            ?? throw new InvalidOperationException("Regex contract type was not found: " + contractTypeName);
        return TransformAll(type, text, maximumMatches);
    }

    public static object TransformAll(Type contractType, string text, int maximumMatches = 10000)
    {
        ArgumentNullException.ThrowIfNull(contractType);
        text ??= "";
        IRegexCapturedText transformer = CreateTransformer(contractType);
        MatchCollection matches;
        try
        {
            matches = Regex.Matches(
                text,
                transformer.RegexPattern,
                RegexOptions.CultureInvariant,
                MatchTimeout);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException(
                "Regex contract type has an invalid pattern: " + contractType.FullName + ". " + ex.Message,
                ex);
        }
        catch (RegexMatchTimeoutException ex)
        {
            throw new InvalidOperationException(
                "Regex matching timed out for contract type: " + contractType.FullName + ".",
                ex);
        }

        int limit = Math.Clamp(maximumMatches, 1, 100000);
        if (matches.Count > limit)
        {
            throw new InvalidOperationException(
                "Regex contract type " + contractType.FullName + " produced more than " + limit + " matches.");
        }

        Type listType = typeof(List<>).MakeGenericType(transformer.ResultType);
        IList results = (IList)(Activator.CreateInstance(listType)
            ?? throw new InvalidOperationException("Could not create regex result list."));
        foreach (Match match in matches)
        {
            object result = transformer.Transform(match);
            if (!transformer.ResultType.IsInstanceOfType(result))
            {
                throw new InvalidOperationException(
                    "Regex contract type " + contractType.FullName
                    + " returned " + (result?.GetType().FullName ?? "null")
                    + " instead of " + transformer.ResultType.FullName + ".");
            }

            results.Add(result);
        }

        return results;
    }

    private static IRegexCapturedText CreateTransformer(Type contractType)
    {
        if (!typeof(IRegexCapturedText).IsAssignableFrom(contractType))
        {
            throw new InvalidOperationException(
                contractType.FullName + " does not implement " + typeof(IRegexCapturedText).FullName + ".");
        }

        if (Activator.CreateInstance(contractType) is not IRegexCapturedText transformer)
        {
            throw new InvalidOperationException(
                "Regex contract type must have a public parameterless constructor: " + contractType.FullName);
        }

        if (string.IsNullOrWhiteSpace(transformer.RegexPattern))
        {
            throw new InvalidOperationException("Regex contract type has an empty pattern: " + contractType.FullName);
        }

        return transformer;
    }
}
