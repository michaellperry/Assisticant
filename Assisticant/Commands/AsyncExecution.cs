using System;
using System.Threading;
using System.Threading.Tasks;
using Assisticant.Fields;

namespace Assisticant.Commands
{
    /// <summary>
    /// Runs an asynchronous command once at a time. Tracks whether it is running, and whether
    /// it has been asked to stop.
    /// </summary>
    internal sealed class AsyncExecution
    {
        private readonly Observable<bool> _isRunning = new Observable<bool>();
        private readonly Observable<bool> _isCancellationRequested = new Observable<bool>();
        private readonly CommandCondition _condition;
        private readonly Action _isRunningChanged;

        // The latest run's. It is not disposed, because Cancel can finish the run before it
        // returns, and a source without a timer holds nothing that needs to be released.
        private CancellationTokenSource _cancellation;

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

        public bool CanCancel
        {
            get { return _isRunning.Value && !_isCancellationRequested.Value; }
        }

        /// <summary>
        /// Run the command for a caller, who learns how it ended from the task.
        /// </summary>
        public Task Run(Func<CancellationToken, Task> execute)
        {
            return Run(execute, new CancellationTokenSource());
        }

        /// <summary>
        /// Run the command for a view, which has no use for a task. An exception goes to the
        /// UI thread, as it does from any event handler. A second click that arrives before
        /// the view has disabled itself does nothing.
        /// </summary>
        public async void Start(Func<CancellationToken, Task> execute)
        {
            if (IsRunning)
                return;

            var cancellation = new CancellationTokenSource();
            try
            {
                await Run(execute, cancellation);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // The user asked for this. A timeout looks the same, except that nobody
                // canceled this run, so it is still an error.
            }
        }

        /// <summary>
        /// Ask the command to stop. It is running until its method returns.
        /// </summary>
        public void Cancel()
        {
            if (!CanCancel)
                return;

            _isCancellationRequested.Value = true;
            _cancellation.Cancel();
        }

        private async Task Run(Func<CancellationToken, Task> execute, CancellationTokenSource cancellation)
        {
            if (IsRunning)
                throw new InvalidOperationException("The command is already running.");

            _cancellation = cancellation;
            _isCancellationRequested.Value = false;
            SetIsRunning(true);
            try
            {
                // Resumes on the thread that started the command. That is the UI thread, which
                // is where observables have to change, so do not add ConfigureAwait(false).
                await execute(cancellation.Token);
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
