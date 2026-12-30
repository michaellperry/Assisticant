using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Assisticant.Commands
{
    /// <summary>
    /// The command behind a [Command] method that returns a Task. Generated code creates it.
    /// </summary>
    public sealed class GeneratedAsyncCommand : IAsyncCommand
    {
        private readonly Func<CancellationToken, Task> _execute;
        private readonly AsyncExecution _execution;

        /// <summary>
        /// A command that cannot be canceled.
        /// </summary>
        public GeneratedAsyncCommand(Func<Task> execute, Func<bool> canExecute)
            : this(cancel => execute(), canExecute, false)
        {
        }

        /// <summary>
        /// A command that can be canceled through its CancelCommand.
        /// </summary>
        public GeneratedAsyncCommand(Func<CancellationToken, Task> execute, Func<bool> canExecute)
            : this(execute, canExecute, true)
        {
        }

        private GeneratedAsyncCommand(Func<CancellationToken, Task> execute, Func<bool> canExecute, bool canCancel)
        {
            _execute = execute;
            _execution = new AsyncExecution(canExecute,
                () => CanExecuteChanged?.Invoke(this, EventArgs.Empty),
                () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning))));
            if (canCancel)
                CancelCommand = new GeneratedCommand(_execution.Cancel, () => _execution.CanCancel);
        }

        public event EventHandler CanExecuteChanged;
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Asks the command to stop. It is enabled from when the command starts until it is
        /// asked. Null if the command cannot be canceled.
        /// </summary>
        public ICommand CancelCommand { get; }

        public bool IsRunning
        {
            get { return _execution.IsRunning; }
        }

        public bool CanExecute(object parameter)
        {
            return _execution.CanExecute;
        }

        public Task ExecuteAsync()
        {
            return _execution.Run(_execute);
        }

        public void Execute(object parameter)
        {
            _execution.Start(_execute);
        }
    }

    /// <summary>
    /// The command behind a [Command] method that takes a parameter and returns a Task.
    /// Generated code creates it.
    /// </summary>
    public sealed class GeneratedAsyncCommand<T> : IAsyncCommand<T>
    {
        private readonly Func<T, CancellationToken, Task> _execute;
        private readonly AsyncExecution _execution;

        /// <summary>
        /// A command that cannot be canceled.
        /// </summary>
        public GeneratedAsyncCommand(Func<T, Task> execute, Func<bool> canExecute)
            : this((parameter, cancel) => execute(parameter), canExecute, false)
        {
        }

        /// <summary>
        /// A command that can be canceled through its CancelCommand.
        /// </summary>
        public GeneratedAsyncCommand(Func<T, CancellationToken, Task> execute, Func<bool> canExecute)
            : this(execute, canExecute, true)
        {
        }

        private GeneratedAsyncCommand(Func<T, CancellationToken, Task> execute, Func<bool> canExecute, bool canCancel)
        {
            _execute = execute;
            _execution = new AsyncExecution(canExecute,
                () => CanExecuteChanged?.Invoke(this, EventArgs.Empty),
                () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning))));
            if (canCancel)
                CancelCommand = new GeneratedCommand(_execution.Cancel, () => _execution.CanCancel);
        }

        public event EventHandler CanExecuteChanged;
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Asks the command to stop. It is enabled from when the command starts until it is
        /// asked. Null if the command cannot be canceled.
        /// </summary>
        public ICommand CancelCommand { get; }

        public bool IsRunning
        {
            get { return _execution.IsRunning; }
        }

        public bool CanExecute(object parameter)
        {
            return _execution.CanExecute && CommandParameter.Fits<T>(parameter);
        }

        public Task ExecuteAsync(T parameter)
        {
            return _execution.Run(cancel => _execute(parameter, cancel));
        }

        public void Execute(object parameter)
        {
            _execution.Start(cancel => _execute(CommandParameter.Convert<T>(parameter), cancel));
        }
    }
}
