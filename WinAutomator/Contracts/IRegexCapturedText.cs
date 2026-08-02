namespace WinAutomator.Contracts;

using System.Text.RegularExpressions;

/// <summary>
/// Non-generic discovery surface for user contract types that recognize text with a regular
/// expression and transform the captured match into a typed workflow value.
/// </summary>
public interface IRegexCapturedText
{
    string RegexPattern { get; }

    string CapturedText { get; }

    Type ResultType { get; }

    object Transform(Match match);
}

/// <summary>
/// Typed implementation surface used by contract classes. The non-generic members are supplied
/// automatically so WinAutomator can discover and invoke implementations loaded at runtime.
/// </summary>
/// <typeparam name="TResult">The workflow type produced from a successful regex match.</typeparam>
public interface IRegexCapturedText<out TResult> : IRegexCapturedText
    where TResult : class
{
    new TResult Transform(Match match);

    Type IRegexCapturedText.ResultType => typeof(TResult);

    object IRegexCapturedText.Transform(Match match)
        => Transform(match) ?? throw new InvalidOperationException("The regex text transformer returned null.");
}
