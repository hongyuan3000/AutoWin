using AutoWin.DynType;

namespace AutoWin.Display;

public static class TreeWindowFactory
{
    public static WinTreeDisplayer CreateForHost(DynHost host, DisplaySettings settings)
    {
        WinTreeDisplayer window = new();
        if (settings is not null)
        {
            window.treeMain.DisplaySettings = settings;
        }

        if (host is not null)
        {
            window.treeMain.Nodes.AddRootHost(host);
        }

        return window;
    }
}
