using System;
using System.Collections.Generic;
using System.Threading;

namespace Assisticant
{
    public class UpdateScheduler
    {
        private static Action<Action> _runOnUIThread;
        private static ThreadLocal<UpdateScheduler> _currentSet = new ThreadLocal<UpdateScheduler>();
        private static List<Action> _futureUpdates = new List<Action>();

        // Updates that the dispatcher tried to run on this thread while a
        // computed was updating.
        [ThreadStatic]
        private static List<Action> _deferredUpdates;

        /// <summary>
        /// Sets the delegate used to marshal scheduled updates onto the UI thread.
        /// Only the first call takes effect; later calls are ignored.
        /// </summary>
        /// <remarks>
        /// <paramref name="runOnUIThread"/> MUST always dispatch asynchronously,
        /// even when called from the UI thread already. Observable&lt;T&gt;.Value's
        /// setter raises Invalidated (which schedules the update via this delegate)
        /// before it stores the new value. If the delegate runs its action inline
        /// instead of posting it, subscribers reading through the delegate will
        /// observe the stale value. WPF's ForView uses
        /// <c>Dispatcher.BeginInvoke</c>; Android's BindingManagerExtensions hops
        /// through <c>ThreadPool.QueueUserWorkItem</c> before
        /// <c>RunOnUiThread</c>. On MAUI, prefer a queuing call such as
        /// <c>IDispatcher.DispatchDelayed(TimeSpan.Zero, action)</c> over
        /// <c>MainThread.BeginInvokeOnMainThread</c>, which runs inline when
        /// already on the main thread.
        /// </remarks>
        public static void Initialize(Action<Action> runOnUIThread)
        {
            if (_runOnUIThread == null)
            {
                _runOnUIThread = runOnUIThread;
                foreach (var update in _futureUpdates)
                    Post(update);
            }
        }

        public static UpdateScheduler Begin()
        {
            // If someone is already capturing the affected set,
            // let them keep that responsibility.
            if (_currentSet.Value != null)
                return null;

            UpdateScheduler currentSet = new UpdateScheduler();
            _currentSet.Value = currentSet;
            return currentSet;
        }

        public static void ScheduleUpdate(Action update)
        {
            UpdateScheduler currentSet = _currentSet.Value;
            if (currentSet != null)
                currentSet._updatables.Add(update);
            else if (_runOnUIThread != null)
                Post(update);
            else
                _futureUpdates.Add(update);
        }

        private static void Post(Action update)
        {
            _runOnUIThread(() => RunOrDefer(update));
        }

        /// <summary>
        /// Runs an update, unless a computed is updating on this thread.
        /// </summary>
        /// <remarks>
        /// A computed that runs a nested message loop (by showing a modal dialog,
        /// for example) lets the dispatcher run other work before it finishes. An
        /// update that ran then would read the prior value of that computed, and
        /// what it read would be recorded as a precedent of that computed.
        /// </remarks>
        private static void RunOrDefer(Action update)
        {
            if (Computed.GetCurrentUpdate() == null)
            {
                update();
            }
            else
            {
                if (_deferredUpdates == null)
                    _deferredUpdates = new List<Action>();
                _deferredUpdates.Add(update);
            }
        }

        /// <summary>
        /// Posts the deferred updates again. Called when the outermost computed
        /// on this thread finishes.
        /// </summary>
        internal static void ResumeDeferredUpdates()
        {
            List<Action> deferredUpdates = _deferredUpdates;
            if (deferredUpdates == null)
                return;

            _deferredUpdates = null;
            foreach (var update in deferredUpdates)
                Post(update);
        }

        private List<Action> _updatables = new List<Action>();

        public IEnumerable<Action> End()
        {
            System.Diagnostics.Debug.Assert(_currentSet.Value == this);
            _currentSet.Value = null;
            return _updatables;
        }
    }
}
