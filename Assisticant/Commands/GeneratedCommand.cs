using System;
using System.Windows.Input;

namespace Assisticant.Commands
{
    /// <summary>
    /// The command behind a [Command] method that returns void. Generated code creates it.
    /// </summary>
    public sealed class GeneratedCommand : ICommand
    {
        private readonly Action _execute;
        private readonly CommandCondition _condition;

        public GeneratedCommand(Action execute, Func<bool> canExecute)
        {
            _execute = execute;
            _condition = new CommandCondition(canExecute ?? (() => true),
                () => CanExecuteChanged?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler CanExecuteChanged;

        public bool CanExecute(object parameter)
        {
            return _condition.Value;
        }

        public void Execute(object parameter)
        {
            _execute();
        }
    }

    /// <summary>
    /// The command behind a [Command] method that takes a parameter and returns void.
    /// Generated code creates it.
    /// </summary>
    public sealed class GeneratedCommand<T> : ICommand
    {
        private readonly Action<T> _execute;
        private readonly CommandCondition _condition;

        public GeneratedCommand(Action<T> execute, Func<bool> canExecute)
        {
            _execute = execute;
            _condition = new CommandCondition(canExecute ?? (() => true),
                () => CanExecuteChanged?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler CanExecuteChanged;

        public bool CanExecute(object parameter)
        {
            return _condition.Value && CommandParameter.Fits<T>(parameter);
        }

        public void Execute(object parameter)
        {
            _execute(CommandParameter.Convert<T>(parameter));
        }
    }
}
