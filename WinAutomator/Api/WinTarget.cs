namespace WinAutomator.Api;

using WinAutomator.Recording;

/// <summary>
/// Runtime handle for a window target acquired by selector and reused by generated scripts.
/// </summary>
public sealed class WinTarget
{
    private readonly long activationHwnd;
    private readonly int firstUseTimeoutMilliseconds;
    private long hwnd;

    public WinTarget(string name, WindowSelector selector, long hwnd, int firstUseTimeoutMilliseconds = 3000)
        : this(name, selector, hwnd, hwnd, firstUseTimeoutMilliseconds)
    {
    }

    private WinTarget(
        string name,
        WindowSelector selector,
        long hwnd,
        long activationHwnd,
        int firstUseTimeoutMilliseconds = 3000)
    {
        this.Name = string.IsNullOrWhiteSpace(name) ? "WindowTarget" : name.Trim();
        this.Selector = selector ?? throw new ArgumentNullException(nameof(selector));
        this.hwnd = hwnd;
        this.activationHwnd = activationHwnd;
        this.firstUseTimeoutMilliseconds = Math.Max(0, firstUseTimeoutMilliseconds);
    }

    public string Name { get; }

    public WindowSelector Selector { get; }

    public long Hwnd => RequireHwnd();

    public bool IsResolved => this.hwnd != 0;

    public AutomationRect Bounds => WinWindow.GetBounds(RequireHwnd());

    public WinTarget BindTo(WinTarget resolvedWindow)
    {
        ArgumentNullException.ThrowIfNull(resolvedWindow);
        long resolvedHwnd = resolvedWindow.RequireHwnd();
        long resolvedActivationHwnd = resolvedWindow.activationHwnd == 0
            ? resolvedHwnd
            : resolvedWindow.activationHwnd;
        return new WinTarget(
            this.Name,
            this.Selector,
            resolvedHwnd,
            resolvedActivationHwnd,
            this.firstUseTimeoutMilliseconds);
    }

    public bool Refresh(int timeoutMilliseconds = 3000)
    {
        DateTime deadline = CreateDeadline(timeoutMilliseconds);
        do
        {
            if (TryResolveOnce())
            {
                return true;
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        return false;
    }

    public bool Exists()
    {
        return this.hwnd != 0
            ? WinWindow.IsWindowHandle(this.hwnd)
            : TryResolveOnce();
    }

    public WindowWaitResult WaitForAppear(int timeoutMilliseconds = 30000)
    {
        if (this.hwnd != 0)
        {
            return WinWindow.IsWindowHandle(this.hwnd)
                ? WindowWaitResult.Success(this)
                : WindowWaitResult.Timeout(this);
        }

        DateTime deadline = CreateDeadline(timeoutMilliseconds);
        do
        {
            if (TryResolveOnce())
            {
                return WindowWaitResult.Success(this);
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        return WindowWaitResult.Timeout(this);
    }

    public bool WaitForDisappear(int timeoutMilliseconds = 30000)
    {
        if (this.hwnd == 0 && !TryResolveOnce())
        {
            return true;
        }

        DateTime deadline = CreateDeadline(timeoutMilliseconds);
        do
        {
            if (!WinWindow.IsWindowHandle(this.hwnd))
            {
                return true;
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        return !WinWindow.IsWindowHandle(this.hwnd);
    }

    public void Activate()
    {
        _ = WinWindow.RequestForeground(this.activationHwnd == 0 ? RequireHwnd() : this.activationHwnd);
    }

    public WinTarget Child(
        string? className = null,
        string? title = null,
        TextMatchMode classMatch = TextMatchMode.Exact,
        TextMatchMode titleMatch = TextMatchMode.Exact,
        int timeoutMilliseconds = 3000)
    {
        long topHwnd = RequireHwnd();
        DateTime deadline = timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        do
        {
            if (RuntimeWindowResolver.TryFindChild(
                topHwnd,
                className,
                title,
                classMatch,
                titleMatch,
                out RecordedWindowSnapshot childWindow))
            {
                return new WinTarget(
                    this.Name + "Child",
                    this.Selector,
                    childWindow.HandleValue,
                    this.activationHwnd,
                    this.firstUseTimeoutMilliseconds);
            }

            if (timeoutMilliseconds <= 0)
            {
                break;
            }

            AutoWin.AW.Sleep(100);
        }
        while (DateTime.UtcNow < deadline);

        throw new InvalidOperationException("Could not find child window for target '" + this.Name + "'.");
    }

    public List<WinTarget> FindChildWindows(
        string? windowText = null,
        TextMatchMode windowTextMatchMode = TextMatchMode.Partial,
        string? className = null,
        TextMatchMode classNameMatchMode = TextMatchMode.Exact,
        bool visibleOnly = true)
    {
        long parentHwnd = RequireHwnd();
        IReadOnlyList<RecordedWindowSnapshot> children = RuntimeWindowResolver.FindDirectChildren(
            parentHwnd,
            windowText,
            windowTextMatchMode,
            className,
            classNameMatchMode,
            visibleOnly);
        long rootActivationHwnd = this.activationHwnd == 0 ? parentHwnd : this.activationHwnd;
        return children
            .Select((child, index) => new WinTarget(
                this.Name + "Child" + (index + 1),
                this.Selector,
                child.HandleValue,
                rootActivationHwnd,
                this.firstUseTimeoutMilliseconds))
            .ToList();
    }

    public void Move(int x, int y)
    {
        _ = WinWindow.Move(RequireHwnd(), x, y);
    }

    public void Resize(int width, int height)
    {
        _ = WinWindow.Resize(RequireHwnd(), width, height);
    }

    public void TopMost()
    {
        _ = WinWindow.SetTopMost(RequireHwnd(), true);
    }

    public void NotTopMost()
    {
        _ = WinWindow.SetTopMost(RequireHwnd(), false);
    }

    public void Maximize()
    {
        _ = WinWindow.Maximize(RequireHwnd());
    }

    public void Minimize()
    {
        _ = WinWindow.Minimize(RequireHwnd());
    }

    public void Iconize()
    {
        _ = WinWindow.Iconize(RequireHwnd());
    }

    public void Restore()
    {
        _ = WinWindow.Restore(RequireHwnd());
    }

    public void Hide()
    {
        _ = WinWindow.Hide(RequireHwnd());
    }

    public void Show()
    {
        _ = WinWindow.Show(RequireHwnd());
    }

    public void Close()
    {
        _ = WinWindow.Close(RequireHwnd());
    }

    public void MouseMove(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.Move(point.X, point.Y);
    }

    public void LeftClick(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.LeftClick(point.X, point.Y);
    }

    public void RightClick(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.RightClick(point.X, point.Y);
    }

    public void MiddleClick(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.MiddleClick(point.X, point.Y);
    }

    public void DoubleClick(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.DoubleClick(point.X, point.Y);
    }

    public void LeftDown(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.LeftDown(point.X, point.Y);
    }

    public void LeftUp(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.LeftUp(point.X, point.Y);
    }

    public void RightDown(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.RightDown(point.X, point.Y);
    }

    public void RightUp(int x, int y, CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint point = ToScreenPoint(x, y, coordinateMode);
        WinMouse.RightUp(point.X, point.Y);
    }

    public void Drag(
        int startX,
        int startY,
        int endX,
        int endY,
        int speedPixelsPerSecond = 4000,
        CoordinateMode coordinateMode = CoordinateMode.TopWindowTopLeft)
    {
        AutomationPoint start = ToScreenPoint(startX, startY, coordinateMode);
        AutomationPoint end = ToScreenPoint(endX, endY, coordinateMode);
        WinMouse.Drag(start.X, start.Y, end.X, end.Y, speedPixelsPerSecond, CoordinateMode.Screen);
    }

    public void SendKeys(string keys)
    {
        Activate();
        WinKeyboard.SendKeys(keys);
    }

    public void SendText(string text)
    {
        Activate();
        WinKeyboard.SendText(text);
    }

    private AutomationPoint ToScreenPoint(int x, int y, CoordinateMode coordinateMode)
    {
        long hwnd = RequireHwnd();
        if (coordinateMode == CoordinateMode.Screen)
        {
            return new AutomationPoint(x, y);
        }

        if (!CoordinateModeGeometry.IsTopWindow(coordinateMode)
            && !CoordinateModeGeometry.IsChildWindow(coordinateMode))
        {
            throw new NotSupportedException("Coordinate mode " + coordinateMode + " is not supported for WinTarget.");
        }

        AutomationRect bounds = WinWindow.GetBounds(hwnd);
        return CoordinateModeGeometry.ResolveToScreen(new AutomationPoint(x, y), bounds, coordinateMode);
    }

    private long RequireHwnd()
    {
        if (this.hwnd == 0 && !Refresh(this.firstUseTimeoutMilliseconds))
        {
            throw new InvalidOperationException("Could not resolve target '" + this.Name + "'.");
        }

        return this.hwnd;
    }

    private bool TryResolveOnce()
    {
        if (!RuntimeWindowResolver.TryFind(this.Selector, out RecordedWindowSnapshot topWindow, out _))
        {
            return false;
        }

        this.hwnd = topWindow.HandleValue;
        return this.hwnd != 0;
    }

    private static DateTime CreateDeadline(int timeoutMilliseconds)
    {
        return timeoutMilliseconds <= 0
            ? DateTime.MinValue
            : DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
    }
}
