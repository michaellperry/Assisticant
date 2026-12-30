using System;
using Assisticant.Fields;

namespace Assisticant.Commands
{
    /// <summary>
    /// Decides whether a command can execute, and says when to ask again. The dependencies of
    /// the condition are discovered, so nobody has to report that it might have changed.
    /// </summary>
    internal sealed class CommandCondition
    {
        private readonly Computed<bool> _canExecute;

        public CommandCondition(Func<bool> canExecute, Action changed)
        {
            _canExecute = new Computed<bool>(canExecute);
            // Deferred, because an observable invalidates its dependents before it stores the
            // new value. See UpdateScheduler.Initialize.
            _canExecute.Invalidated += () => UpdateScheduler.ScheduleUpdate(changed);
        }

        public bool Value
        {
            get { return _canExecute.Value; }
        }
    }
}
