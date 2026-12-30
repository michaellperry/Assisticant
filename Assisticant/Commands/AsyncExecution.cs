using System;
using System.Threading.Tasks;
using Assisticant.Fields;

namespace Assisticant.Commands
{
    /// <summary>
    /// Runs an asynchronous command once at a time, and tracks whether it is running.
    /// </summary>
    internal sealed class AsyncExecution
    {
        private readonly Observable<bool> _isRunning = new Observable<bool>();
        private readonly CommandCondition _condition;
        private readonly Action _isRunningChanged;

        public AsyncExecution(Func<bool> canExecute, Action canExecuteChanged, Action isRunningChanged)
        {
            _isRunningChanged = isRunningChanged;
            _condition = new CommandCondition(
                () => !_isRunning.Value && (canExecute == null || canExecute()),
                canExecuteChanged);
        }

        public bool IsRunning
        {
            get { return _isRunning.Value; }
        }

        public bool CanExecute
        {
            get { return _condition.Value; }
        }

        public async Task Run(Func<Task> execute)
        {
            if (IsRunning)
                throw new InvalidOperationException("The command is already running.");

            SetIsRunning(true);
            try
            {
                // Resumes on the thread that started the command. That is the UI thread, which
                // is where observables have to change, so do not add ConfigureAwait(false).
                await execute();
            }
            finally
            {
                SetIsRunning(false);
            }
        }

        private void SetIsRunning(bool value)
        {
            _isRunning.Value = value;
            UpdateScheduler.ScheduleUpdate(_isRunningChanged);
        }
    }
}
