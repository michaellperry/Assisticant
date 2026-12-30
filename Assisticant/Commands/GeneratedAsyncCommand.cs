using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace Assisticant.Commands
{
    /// <summary>
    /// The command behind a [Command] method that returns a Task. Generated code creates it.
    /// </summary>
    public sealed class GeneratedAsyncCommand : IAsyncCommand
    {
        private readonly Func<Task> _execute;
        private readonly AsyncExecution _execution;

        public GeneratedAsyncCommand(Func<Task> execute, Func<bool> canExecute)
        {
            _execute = execute;
            _execution = new AsyncExecution(canExecute,
                () => CanExecuteChanged?.Invoke(this, EventArgs.Empty),
                () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning))));
        }

        public event EventHandler CanExecuteChanged;
        public event PropertyChangedEventHandler PropertyChanged;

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

        /// <summary>
        /// Start the command for a view, which has no use for a task. An exception goes to the
        /// UI thread, as it does from any event handler. A second click that arrives before
        /// the view has disabled itself does nothing.
        /// </summary>
        public async void Execute(object parameter)
        {
            if (!IsRunning)
                await ExecuteAsync();
        }
    }

    /// <summary>
    /// The command behind a [Command] method that takes a parameter and returns a Task.
    /// Generated code creates it.
    /// </summary>
    public sealed class GeneratedAsyncCommand<T> : IAsyncCommand<T>
    {
        private readonly Func<T, Task> _execute;
        private readonly AsyncExecution _execution;

        public GeneratedAsyncCommand(Func<T, Task> execute, Func<bool> canExecute)
        {
            _execute = execute;
            _execution = new AsyncExecution(canExecute,
                () => CanExecuteChanged?.Invoke(this, EventArgs.Empty),
                () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning))));
        }

        public event EventHandler CanExecuteChanged;
        public event PropertyChangedEventHandler PropertyChanged;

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
            return _execution.Run(() => _execute(parameter));
        }

        /// <summary>
        /// Start the command for a view, which has no use for a task. An exception goes to the
        /// UI thread, as it does from any event handler. A second click that arrives before
        /// the view has disabled itself does nothing.
        /// </summary>
        public async void Execute(object parameter)
        {
            if (!IsRunning)
                await ExecuteAsync(CommandParameter.Convert<T>(parameter));
        }
    }
}
