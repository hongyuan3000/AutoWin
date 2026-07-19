using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.Aws;
public static class FilterMatcher
{
    public static bool MatchesFilter(string input, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        var subFilters = new List<(string op, string token)>();
        int i = 0;

        while (i < filter.Length)
        {
            string op = null;

            // Detect operator
            if (filter[i] == '&' || filter[i] == '|')
            {
                op = filter[i].ToString();
                i++;
                if (i < filter.Length && filter[i] == '!')
                {
                    op += "!";
                    i++;
                }
            }
            else if (filter[i] == '!')
            {
                // Leading '!' treated as '&!'
                op = "&!";
                i++;
            }

            // Extract token
            int start = i;
            while (i < filter.Length && filter[i] != '&' && filter[i] != '|')
                i++;
            string token = filter.Substring(start, i - start).Trim();

            if (string.IsNullOrEmpty(token))
                continue;

            // First token has no operator: default to '&' (or '&!' if negated)
            if (subFilters.Count == 0 && op == null)
                op = "&";

            subFilters.Add((op, token));
        }

        // Now evaluate left to right
        bool result = true;
        foreach (var (op, token) in subFilters)
        {
            bool contains = input.Contains(token);
            bool value = op.EndsWith("!") ? !contains : contains;

            if (op.StartsWith("&"))
                result = result && value;
            else if (op.StartsWith("|"))
                result = result || value;
            else
                throw new InvalidOperationException($"Unknown operator: {op}");
        }

        return result;
    }
    public static List<(string op, string token)> SplitWithOperators(string input, string[] operators)
    {
        var result = new List<(string op, string token)>();

        if (string.IsNullOrWhiteSpace(input))
            return result;

        int i = 0;
        while (i < input.Length)
        {
            string op = "";
            int matchLen = 0;

            // Try to match any operator at current position
            foreach (var candidate in operators)
            {
                if (candidate.Length == 0) continue;
                if (i + candidate.Length <= input.Length &&
                    input.Substring(i, candidate.Length) == candidate &&
                    candidate.Length > matchLen)
                {
                    op = candidate;
                    matchLen = candidate.Length;
                }
            }

            if (matchLen > 0)
                i += matchLen;

            // Read until next operator match
            int start = i;
            while (i < input.Length)
            {
                bool nextOpMatch = false;
                foreach (var candidate in operators)
                {
                    if (candidate.Length == 0) continue;
                    if (i + candidate.Length <= input.Length &&
                        input.Substring(i, candidate.Length) == candidate)
                    {
                        nextOpMatch = true;
                        break;
                    }
                }
                if (nextOpMatch)
                    break;
                i++;
            }

            string token = input.Substring(start, i - start).Trim();
            result.Add((result.Count == 0 && op != "" ? "" : op, token));
        }

        return result;
    }
}