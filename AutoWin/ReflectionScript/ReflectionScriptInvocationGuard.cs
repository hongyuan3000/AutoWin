namespace AutoWin.ReflectionScript;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AutoWin.DynType;

internal static class ReflectionScriptInvocationGuard
{
    private const int MaximumDepth = 32;
    private static readonly AsyncLocal<List<InvocationEntry>> CurrentStack = new();

    public static IDisposable Enter(DynHost host, string memberName)
    {
        List<InvocationEntry> stack = CurrentStack.Value ??= [];
        InvocationEntry entry = new(host.HostId, memberName ?? "");
        int existingIndex = stack.FindIndex(item => item == entry);
        if (existingIndex >= 0)
        {
            string cycle = string.Join(
                " -> ",
                stack.Skip(existingIndex)
                    .Append(entry)
                    .Select(item => item.MemberName + "@" + item.HostId.ToString("N")[..8]));
            throw new InvalidOperationException("Circular ReflectionScript EM call blocked: " + cycle + ".");
        }

        if (stack.Count >= MaximumDepth)
        {
            throw new InvalidOperationException(
                "ReflectionScript EM call depth exceeded " + MaximumDepth + ".");
        }

        stack.Add(entry);
        return new Scope(stack);
    }

    private readonly record struct InvocationEntry(Guid HostId, string MemberName);

    private sealed class Scope(List<InvocationEntry> stack) : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            if (stack.Count > 0)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            if (stack.Count == 0)
            {
                CurrentStack.Value = null;
            }
        }
    }
}
