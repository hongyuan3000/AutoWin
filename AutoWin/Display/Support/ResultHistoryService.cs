using System;
using System.Collections.Generic;

namespace AutoWin.Display;

public class ResultHistoryService
{
    public const int DefaultMaxResults = 1000;

    private readonly List<RunResult> m_results = new();
    private int maxResults = DefaultMaxResults;

    public static ResultHistoryService Current { get; } = new();

    public event EventHandler Changed;

    public int MaxResults
    {
        get => this.maxResults;
        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Max results must be positive.");
            }

            this.maxResults = value;
            TrimFromStart();
            this.Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Add(RunResult result)
    {
        m_results.Add(result);
        TrimFromStart();
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Insert(int index, RunResult result)
    {
        m_results.Insert(index, result);
        TrimFromEnd();
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        m_results.Clear();
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    public List<RunResult> GetSnapshot()
    {
        return new List<RunResult>(m_results);
    }

    private void TrimFromStart()
    {
        int excess = m_results.Count - this.maxResults;
        if (excess > 0)
        {
            m_results.RemoveRange(0, excess);
        }
    }

    private void TrimFromEnd()
    {
        int excess = m_results.Count - this.maxResults;
        if (excess > 0)
        {
            m_results.RemoveRange(this.maxResults, excess);
        }
    }
}
