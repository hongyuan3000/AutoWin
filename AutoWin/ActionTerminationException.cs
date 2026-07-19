using System;

namespace AutoWin;

/// <summary>
/// Signals that the current action sequence should stop without showing an error object.
/// </summary>
public class ActionTerminationException : Exception
{
    public ActionTerminationException()
    {
    }

    public ActionTerminationException(string message)
        : base(message)
    {
    }

    public ActionTerminationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal ActionTerminationException(string message, ActionInterruptionRecord interruption)
        : base(message)
    {
        this.Interruption = interruption;
    }

    public ActionInterruptionRecord Interruption { get; }
}
