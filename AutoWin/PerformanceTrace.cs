using System;
using System.Diagnostics;

namespace AutoWin;

internal static class PerformanceTrace
{
    public static bool Enabled { get; set; }
    public static TimeSpan MinimumDuration { get; set; } = TimeSpan.FromMilliseconds(25);

    public static IDisposable Measure(string name)
    {
        return Enabled ? new Scope(name) : NullScope.Instance;
    }

    private sealed class Scope : IDisposable
    {
        private readonly string m_name;
        private readonly Stopwatch m_stopwatch = Stopwatch.StartNew();

        public Scope(string name)
        {
            this.m_name = name;
        }

        public void Dispose()
        {
            this.m_stopwatch.Stop();
            if (this.m_stopwatch.Elapsed >= MinimumDuration)
            {
                Debug.WriteLine($"AutoWin performance: {this.m_name} took {this.m_stopwatch.ElapsedMilliseconds} ms");
            }
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();

        public void Dispose()
        {
        }
    }
}
