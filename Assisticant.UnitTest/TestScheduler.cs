using System;
using System.Collections.Generic;

namespace Assisticant.UnitTest
{
    // UpdateScheduler.Initialize is first-call-wins and process-wide, so every
    // test class must go through this one harness.
    public static class TestScheduler
    {
        private static readonly Queue<Action> _queue = new Queue<Action>();
        private static bool _initialized;

        // When true, updates run the moment they're scheduled, which is what the
        // contract of UpdateScheduler.Initialize forbids a real dispatcher to do.
        public static bool RunInline { get; set; }

        public static void Reset()
        {
            if (!_initialized)
            {
                UpdateScheduler.Initialize(a => { if (RunInline) a(); else _queue.Enqueue(a); });
                _initialized = true;
            }
            RunInline = false;
            _queue.Clear();
        }

        public static void Process()
        {
            while (_queue.Count > 0)
                _queue.Dequeue()();
        }
    }
}
