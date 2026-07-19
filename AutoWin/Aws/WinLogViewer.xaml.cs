using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AutoWin.Aws;
using static System.Net.Mime.MediaTypeNames;
using System.ComponentModel;
using AutoWin.Display;
using System.Text.RegularExpressions;

namespace AutoWin;

/// <summary>
/// Interaction logic for WinLogViewer.xaml
/// </summary>
public partial class WinLogViewer : Window
{
    public List<Log> BackLogs = new();
    public List<Log> Logs = new();
    public List<string> RecentFilters = new();
    public WinLogViewer()
    {
        InitializeComponent();
        this.dgLogs.ItemsSource = this.Logs;
        this.tboxLogStreamFile.Text = System.IO.Path.Combine(Environment.GetFolderPath( Environment.SpecialFolder.MyDocuments), "awLog.txt");
    }
    public void AddLog(string logEvent, string logCategory = null, string note = null, string logFile = null)
    {
        int maxLine = 1000;
        try
        {
            maxLine = int.Parse(this.txtMaxLines.Text);
        }
        catch (Exception )
        {

        }
        Log log1 = new Log(logEvent, logCategory, note);
        this.Logs.Insert(0, log1);
        if (this.Logs.Count > maxLine) 
        {
            int halfMax=maxLine/2;
            this.BackLogs.InsertRange(0, this.Logs.GetRange(halfMax, this.Logs.Count-halfMax));
            this.Logs.RemoveRange(halfMax, this.Logs.Count-halfMax);
        }
        this.dgLogs.Items.Refresh();
        if (logFile != null)
        {
            this.tboxLogStreamFile.Text=logFile;
            this.writeLogToDisk(log1);
        }
        else
        {
            this.tboxLogStreamFile.Text = "";
        }
    }



    private void writeLogToDisk(Log log)
    {
        try
        {
            string filename = this.tboxLogStreamFile.Text?.Trim();
            if (string.IsNullOrWhiteSpace(filename))
            {
                return;
            }

            string dirname=System.IO.Path.GetDirectoryName(filename);
            if (!string.IsNullOrWhiteSpace(dirname) && !System.IO.Directory.Exists(dirname))
            {
                System.IO.Directory.CreateDirectory(dirname);
            }
            System.IO.File.AppendAllText(filename, log.ToString());
        }
        catch (Exception ex)
        {
            this.Logs.Insert(0, new Log(ex.Message, "ERROR","writeLogToDisk"));
            this.dgLogs.Items.Refresh();
        }

    }

    private bool isFilterOk(object logObj)
    {
        Log log = logObj as Log;
        if (log == null) { return false; }       
        string searchText = this.tboxFilter.Text.Trim();
        if (string.IsNullOrEmpty(searchText)) { return true; }
        string logStr =log.ToString();
        if (!this.chkCaseSensitive.IsChecked.GetValueOrDefault())
        {
            logStr=logStr.ToLower();
            searchText = searchText.ToLower();
        }
        if (this.chkUseRegEx.IsChecked.GetValueOrDefault())
        {
            return Regex.IsMatch(logStr, searchText);
        } 
        else
        {
            return FilterMatcher.MatchesFilter(logStr, searchText);
        }
    }


    private void tboxFilter_TextChanged(object sender, TextChangedEventArgs e)
    {
        ICollectionView view1 = CollectionViewSource.GetDefaultView(this.dgLogs.ItemsSource);
        string searchText = this.tboxFilter.Text.Trim();
        if (searchText == "")
        {
            view1.Filter = null;
            return;
        }
        view1.Filter = isFilterOk;
        view1.Refresh();
    }

    private void miAddLine_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.dgLogs.CancelEdit();
            this.AddLog("");
        }
        catch (Exception e1)
        {
            AW.PromptChoice(e1.Message);
        }
    }

    public List<string> OpenTsvLog(string filename)
    {
        List<string> notParsed = new();
        string[] lines = System.IO.File.ReadAllLines(filename);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split('\t');
            try
            {
                this.Logs.Add(new Log(cols[1], cols[2], cols[3]) { LogTime = DateTime.Parse(cols[0]) });
            }
            catch (Exception)
            {
                notParsed.Add(lines[i]);
            }
        }
        this.Logs.Reverse();
        this.dgLogs.Items.Refresh();
        if (notParsed.Count > 0)
        {
            return notParsed;
        }else
        {
            return null;
        }
    }

    private void miOpenLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Filter = "Serialization Files|*.ser|TSV Files|*.tsv|All Files|*.*";
            if (dlg.ShowDialog().Value)
            {
                foreach (string filename in dlg.FileNames)
                {
                    if (System.IO.Path.GetExtension(filename).ToLower() == ".ser")
                    {
                        List<Log> tmp = (List<Log>)SerializeExt.DeserializeData(dlg.FileName);
                        this.Logs.AddRange(tmp);
                    }
                    else //open as TSV file
                    {
                        var notParsed = this.OpenTsvLog(filename);
                        if (notParsed != null) AW.ShowList(notParsed, "Lines that are not parsed", "Log parsing error");
                    }
                }
                this.dgLogs.Items.Refresh();
            }
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void miSaveLog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Microsoft.Win32.SaveFileDialog dlg = new();
            dlg.Filter = "Serialization Files|*.ser|TSV files|*.tsv|All Files|*.*";
            dlg.AddExtension = true;
            if (dlg.ShowDialog().GetValueOrDefault() == true)
            {
                if (System.IO.Path.GetExtension(dlg.FileName).ToLower() == ".tsv")
                {
                    List<string> lines = new();
                    lines.Add($"{nameof(Log.LogTime)}\t{nameof(Log.LogEvent)}\t{nameof(Log.Category)}\t{nameof(Log.Note)}");
                    foreach (Log log1 in this.Logs)
                    {
                        lines.Add($"{log1.LogTime}\t{log1.LogEvent}\t{log1.Category}\t{log1.Note}");
                    }
                    System.IO.File.WriteAllLines(dlg.FileName, lines);
                }
                else
                {
                    SerializeExt.SerializeData(dlg.FileName);
                }
            }
        }
        catch (Exception ex)
        {

            AW.PromptChoice(ex.Message);
        }
    }

    private void miClearLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.Logs.Clear();
            this.dgLogs.Items.Refresh ();
        }
        catch (Exception ex)
        {

            AW.PromptChoice(ex.Message);
        }
    }

    private void miShowListDisplayer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            List<Log> fullLogs = [.. this.Logs, .. this.BackLogs];
            WinListDisplayer win1 = new(fullLogs, null, "Advanced edit of logs", "logs");
            win1.Show();
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void miSortLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            this.Logs.Sort((a,b)=>-a.LogTime.CompareTo(b.LogTime));
        }
        catch (Exception ex)
        {
            AW.PromptChoice(ex.Message);
        }
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        if (AW.m_logViewer == this)   AW.m_logViewer = null;
    }
}
