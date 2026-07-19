using AutoWin.DynType;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AutoWin.Display
{
    /// <summary>
    /// Interaction logic for WinDictDisplayer.xaml
    /// </summary>
    public partial class WinDictDisplayer : Window
    {
        public string ButtonClicked;
        public bool ShowButtons
        {
            get => this.borderButtons.Visibility == Visibility.Visible;
            set => this.borderButtons.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        public WinDictDisplayer(IDictionary list, string prompt = null, string title = null, string hostName = null, params string[] buttonTexts)
        {
            InitializeComponent();
            this.frame.Host = new DynHost(list, list.GetType());
            this.frame.Display();
            if (prompt is not null || buttonTexts.Length > 0)
            {
                this.blockPrompt.Visibility = prompt is null ? Visibility.Collapsed : Visibility.Visible;
                this.borderButtons.Visibility = Visibility.Visible;
                this.blockPrompt.Text = prompt;
                if (buttonTexts.Length > 0)
                {
                    for (int i = 0; i < buttonTexts.Length; i++)
                    {
                        AddDialogActionButton(buttonTexts[i], isDefault: i == 0);
                    }
                }
                else
                {
                    AddDialogActionButton("Ok", isDefault: true);
                }

            }
            if (title is not null)
            {
                this.Title = title;
            }
            this.frame.EditorMode = true;
            if (hostName is not null)
            {
                this.frame.blockMemberName.Text = hostName;
            }
        }

        public DictDisplayer DictDisplayer => (DictDisplayer)this.frame.Editor;

        public IDictionary Dict => (IDictionary)this.frame.Host.Data;
        public IKeyValue SelectedItem =>IKeyValue.Create(this.DictDisplayer.KeyType, this.DictDisplayer.ValueType, this.SelectedKey, this.SelectedValue);
        public object SelectedKey => (this.DictDisplayer.dgItems.SelectedItem as DynHost)?.DefArgs[0];
        public object SelectedValue => (this.DictDisplayer.dgItems.SelectedItem as DynHost)?.Data;
        internal bool IsPromptVisible => this.blockPrompt.Visibility == Visibility.Visible;

        internal string[] DialogButtonTexts => this.dockButtons.Children
            .OfType<Button>()
            .Select(button => button.Content?.ToString())
            .ToArray();

        internal string DefaultDialogButtonText => this.dockButtons.Children
            .OfType<Button>()
            .FirstOrDefault(button => button.IsDefault)
            ?.Content
            ?.ToString();

        public IDictionary SelectedItems
        {
            get
            {
                IDictionary dict = Activator.CreateInstance(this.DictDisplayer.DictType) as IDictionary;
                foreach (DynHost host1 in this.DictDisplayer.dgItems.SelectedItems)
                {
                    dict.Add(host1.DefArgs[0], host1.Data);
                }
                return dict;
            }
        }
        public IList SelectedKeys
        {
            get
            {
                IList list = Activator.CreateInstance(typeof(List<>).MakeGenericType(this.DictDisplayer.KeyType)) as IList;
                foreach (DynHost host1 in this.DictDisplayer.dgItems.SelectedItems)
                {
                    list.Add(host1.DefArgs[0]);
                }
                return list;
            }
        }
        public IList SelectedValues
        {
            get
            {
                IList list = Activator.CreateInstance(typeof(List<>).MakeGenericType(this.DictDisplayer.ValueType)) as IList;
                foreach (DynHost host1 in this.DictDisplayer.dgItems.SelectedItems)
                {
                    list.Add(host1.Data);
                }
                return list;
            }
        }

        private void AddDialogActionButton(string buttonText, bool isDefault)
        {
            Button button = new()
            {
                Content = buttonText,
                MinWidth = 80,
                IsDefault = isDefault
            };
            button.Click += this.bttnOk_Click;
            int cancelIndex = this.dockButtons.Children.IndexOf(this.bttnCancel);
            this.dockButtons.Children.Insert(cancelIndex < 0 ? this.dockButtons.Children.Count : cancelIndex, button);
        }


        private void bttnOk_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Button button = (Button)sender;
                this.ButtonClicked = button.Content.ToString();
                this.DialogResult = true;
            }
            catch (Exception)
            {
            }

            this.Close();
        }

        private void bttnCancel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                this.ButtonClicked = "Cancel";
                this.DialogResult = false;
            }
            catch (Exception)
            {
            }
            this.Close();
        }
    }
}
