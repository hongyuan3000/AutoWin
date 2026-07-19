using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AutoWin;

public static class ActionInterruptionService
{
    private const int VK_CAPITAL = 0x14;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    private static readonly object SyncRoot = new();
    private static readonly AsyncLocal<ExecutionLocation> CurrentExecution = new();
    private static int capsLockScopeCount;
    private static bool originalCapsLockState;

    public static bool IsCapsLockSuspensionActive
    {
        get
        {
            lock (SyncRoot)
            {
                return capsLockScopeCount > 0;
            }
        }
    }

    public static IDisposable BeginCapsLockSuspensionScope(bool enabled = true)
    {
        if (!enabled)
        {
            return NoopDisposable.Instance;
        }

        lock (SyncRoot)
        {
            if (capsLockScopeCount == 0)
            {
                originalCapsLockState = IsCapsLockOn();
                SetCapsLock(false);
            }

            capsLockScopeCount++;
        }

        return new CapsLockSuspensionScope();
    }

    public static void ThrowIfCapsLockSuspensionRequested()
    {
        if (!IsCapsLockSuspensionActive || !IsCapsLockOn())
        {
            return;
        }

        SetCapsLock(false);
        string reply = AW.PromptChoice(
            "CapsLock interruption requested.",
            "Stop",
            "Resume");
        if (!string.Equals(reply, "Resume", StringComparison.Ordinal))
        {
            throw new ActionTerminationException(
                "Stopped by CapsLock interruption.",
                CreateInterruptionRecord("CapsLock Stop"));
        }
    }

    internal static IDisposable BeginExecutionLocation(
        Guid hostId,
        string hostType,
        string extensionMember)
    {
        ExecutionLocation previous = CurrentExecution.Value;
        CurrentExecution.Value = new ExecutionLocation
        {
            HostId = hostId.ToString(),
            HostType = hostType ?? "",
            ExtensionMember = extensionMember ?? ""
        };
        return new ExecutionLocationScope(previous);
    }

    internal static void SetExecutionLocation(string location)
    {
        if (CurrentExecution.Value is { } current)
        {
            current.Location = location ?? "";
        }
    }

    internal static ActionInterruptionRecord CreateInterruptionRecord(string reason)
    {
        ExecutionLocation current = CurrentExecution.Value;
        return new ActionInterruptionRecord
        {
            Reason = reason ?? "",
            HostId = current?.HostId ?? "",
            HostType = current?.HostType ?? "",
            ExtensionMember = current?.ExtensionMember ?? "",
            Location = current?.Location ?? ""
        };
    }

    private static bool IsCapsLockOn()
    {
        return (GetKeyState(VK_CAPITAL) & 1) != 0;
    }

    private static void SetCapsLock(bool enabled)
    {
        if (IsCapsLockOn() == enabled)
        {
            return;
        }

        keybd_event(VK_CAPITAL, 0x45, 0, UIntPtr.Zero);
        keybd_event(VK_CAPITAL, 0x45, KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    private sealed class CapsLockSuspensionScope : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            lock (SyncRoot)
            {
                if (capsLockScopeCount <= 0)
                {
                    return;
                }

                capsLockScopeCount--;
                if (capsLockScopeCount == 0)
                {
                    SetCapsLock(originalCapsLockState);
                }
            }
        }
    }

    private sealed class NoopDisposable : IDisposable
    {
        public static NoopDisposable Instance { get; } = new();

        public void Dispose()
        {
        }
    }

    private sealed class ExecutionLocation
    {
        public string HostId { get; init; } = "";

        public string HostType { get; init; } = "";

        public string ExtensionMember { get; init; } = "";

        public string Location { get; set; } = "";
    }

    private sealed class ExecutionLocationScope(ExecutionLocation previous) : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            CurrentExecution.Value = previous;
        }
    }

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    private static extern void keybd_event(int bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
}
