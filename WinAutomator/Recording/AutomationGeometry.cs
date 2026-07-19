namespace WinAutomator.Recording;

[Serializable]
public readonly record struct AutomationPoint(int X, int Y)
{
    public static AutomationPoint Empty { get; } = new(0, 0);
}

[Serializable]
public readonly record struct AutomationSize(int Width, int Height)
{
    public static AutomationSize Empty { get; } = new(0, 0);
}

[Serializable]
public readonly record struct AutomationRect(int X, int Y, int Width, int Height)
{
    public static AutomationRect Empty { get; } = new(0, 0, 0, 0);

    public int Left => this.X;

    public int Top => this.Y;

    public int Right => this.X + this.Width;

    public int Bottom => this.Y + this.Height;

    public AutomationPoint Location => new(this.X, this.Y);

    public AutomationSize Size => new(this.Width, this.Height);

    public bool Contains(AutomationPoint point)
    {
        return point.X >= this.Left
            && point.X < this.Right
            && point.Y >= this.Top
            && point.Y < this.Bottom;
    }
}
