using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AutoWin.Display;

public class InputBindingDelegateCommand : ICommand
{
    // Specify the keys and mouse actions that invoke the command. 
    public object Parameter;
    public Key GestureKey { get; set; } = Key.None;
    public ModifierKeys GestureModifier { get; set; } = ModifierKeys.None;
    public MouseAction MouseGesture { get; set; } = MouseAction.None;

    Action<InputBindingDelegateCommand> _executeDelegate;

    public InputBindingDelegateCommand(Action<InputBindingDelegateCommand> executeDelegate)
    {
        _executeDelegate = executeDelegate;
    }

    public void Execute(object parameter)
    {
        this.Parameter = parameter;
        _executeDelegate(this);
    }

    public bool CanExecute(object parameter) { return true; }
    public event EventHandler CanExecuteChanged
    {
        add { }
        remove { }
    }
    public InputBinding GetInputBinding(object commandParameter = null)
    {
        if (MouseGesture == MouseAction.None)
        {
            KeyBinding kb = new KeyBinding() { Key = this.GestureKey, Command = this, CommandParameter = commandParameter };
            if (this.GestureModifier != ModifierKeys.None) kb.Modifiers = this.GestureModifier;
            return kb;
        }
        else
        {
            MouseBinding mb = new() { Command = this, CommandParameter = commandParameter, MouseAction = this.MouseGesture };
            return mb;
        }
    }
}
