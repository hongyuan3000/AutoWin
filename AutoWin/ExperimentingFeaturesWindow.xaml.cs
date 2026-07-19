using System;
using System.Collections;
using System.Collections.Generic;
using System.Windows;
using AutoWin.Display;
using AutoWin.ExtensionMethods;
using AutoWin.ExtensionMethods.Skins;

namespace AutoWin;

public partial class ExperimentingFeaturesWindow : Window
{
    public ExperimentingFeaturesWindow()
    {
        InitializeComponent();
    }

    public class DofL : Dictionary<string, List<int>>
    {
    }

    private void bttnStartWinInfoMgr_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Window Info Manager moved to the unfinished AutoWin.WinInput project.");
    }

    private void bttnStartWinInput_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Input Script Generator moved to the unfinished AutoWin.WinInput project.");
    }

    private void bttnStartItemMapper_Click(object sender, RoutedEventArgs e)
    {
        List<string> list1 = new() { "one", "two", "three", "101", "105" };
        List<string> list2 = new() { "1", "2", "3", "101", "104", "105" };
        WinObjectMapper win1 = new(list1, list2);
        win1.Show();
    }

    private void bttnStartListDisplayerListOfList_Click(object sender, RoutedEventArgs e)
    {
        List<int> list1 = new() { 1, 2, 3 };
        List<int> list2 = new() { 5, 7 };
        List<int> list3 = new() { 8, 9, 10 };
        List<List<int>> list4 = new() { list1, list2, list3 };
        var win1 = new WinListDisplayer(list4, null, "list of list", "integers");
        win1.Show();
    }

    private void bttnAwFuncs_Click(object sender, RoutedEventArgs e)
    {
        AW.ShowMethodRunner(new AW(), typeof(object));
    }

    private void bttnTest_Click(object sender, RoutedEventArgs e)
    {
        List<Skin> skins = new();
        string[] arr = ["hello"];
        Skin skin1 = Skin.CreateSkin(typeof(ArraySkin<>), arr);
        skins.Add(skin1);
        DofL dl = new();
        dl.DictOfListExt().AddToList("a", 1);
        Skin skin2 = Skin.CreateSkin(typeof(DictionaryOfListSkin<,>), new DofL());
        skins.Add(skin2);
        AW.ShowObjectDialog(skins);
    }
}
