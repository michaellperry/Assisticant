using System;
using System.Threading;
using Assisticant.Fields;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Assisticant.UnitTest
{
    // A computed that runs a nested message loop (by showing a modal dialog, for
    // example) lets the dispatcher run scheduled updates in the middle of the
    // computed. Another thread can also read a computed while it is updating.
    // These tests put that work at an exact point by running it from a hook.
    [TestClass]
    public class ReentrantUpdateTest
    {
        private Entry _entry;

        [TestInitialize]
        public void Initialize()
        {
            TestScheduler.Reset();
            _entry = new Entry();
        }

        [TestMethod]
        public void SubscriberSeesNewValueWhenItsUpdateIsPumpedDuringPrecedent()
        {
            int seen = 0;
            _entry.Subscribe(cursor => seen = cursor);
            TestScheduler.Process();

            _entry.Field = 2;
            _entry.WhileComputingCursor = TestScheduler.Process;
            int fetch = _entry.Cursor;
            TestScheduler.Process();

            seen.Should().Be(2);
            _entry.DisplayedCursor.Should().Be(2);
        }

        [TestMethod]
        public void PumpedUpdateWaitsForOutermostComputed()
        {
            bool ranDuringCursor = false;
            bool ran = false;
            UpdateScheduler.ScheduleUpdate(() => ran = true);

            _entry.WhileComputingCursor = () =>
            {
                TestScheduler.Process();
                ranDuringCursor = ran;
            };
            // Reading the outer computed runs the cursor nested inside it.
            _entry.AfterCursorRead = () =>
            {
                TestScheduler.Process();
                ranDuringCursor = ranDuringCursor || ran;
            };
            int fetch = _entry.DisplayedCursor;
            ranDuringCursor.Should().BeFalse();

            TestScheduler.Process();
            ran.Should().BeTrue();
        }

        [TestMethod]
        public void ComputedDoesNotDependUponWhatAPumpedUpdateReads()
        {
            var unrelated = new Observable<int>(1);
            UpdateScheduler.ScheduleUpdate(() => { int read = unrelated.Value; });
            _entry.WhileComputingCursor = TestScheduler.Process;
            int fetch = _entry.Cursor;

            unrelated.Value = 2;
            _entry.IsCursorUpToDate.Should().BeTrue();

            _entry.Field = 2;
            _entry.IsCursorUpToDate.Should().BeFalse();
        }

        [TestMethod]
        public void PumpedUpdateStillRunsWhenComputedThrows()
        {
            bool ran = false;
            UpdateScheduler.ScheduleUpdate(() => ran = true);
            _entry.WhileComputingCursor = () =>
            {
                TestScheduler.Process();
                throw new InvalidOperationException("From the computed");
            };

            try
            {
                int fetch = _entry.Cursor;
                Assert.Fail("The computed should have thrown.");
            }
            catch (InvalidOperationException)
            {
            }
            ran.Should().BeFalse();

            TestScheduler.Process();
            ran.Should().BeTrue();
        }

        [TestMethod]
        public void ReaderOnAnotherThreadIsOutOfDateWhenPrecedentFinishes()
        {
            int fetch = _entry.DisplayedCursor;

            _entry.Field = 2;
            _entry.WhileComputingCursor = () => OnAnotherThread(() => fetch = _entry.DisplayedCursor);
            _entry.Cursor.Should().Be(2);

            _entry.DisplayedCursor.Should().Be(2);
        }

        [TestMethod]
        public void SubscriberIsNotifiedWhenPrecedentWasUpdatingOnAnotherThread()
        {
            int seen = 0;
            _entry.Subscribe(cursor => seen = cursor);
            TestScheduler.Process();

            _entry.Field = 2;
            _entry.WhileComputingCursor = () => OnAnotherThread(TestScheduler.Process);
            int fetch = _entry.Cursor;
            TestScheduler.Process();

            seen.Should().Be(2);
        }

        [TestMethod]
        public void ReaderIsOutOfDateWhenPrecedentChangedBeforeItWasRead()
        {
            int fetch = _entry.DisplayedCursor;

            _entry.Field = 2;
            _entry.WhileComputingCursor = () => OnAnotherThread(() =>
            {
                _entry.Field = 3;
                fetch = _entry.DisplayedCursor;
            });
            fetch = _entry.Cursor;

            _entry.DisplayedCursor.Should().Be(3);
        }

        [TestMethod]
        public void DirectSubscriberIsNotifiedWhenComputedWasUpdatingOnAnotherThread()
        {
            int seen = 0;
            _entry.SubscribeToCursor(cursor => seen = cursor);
            TestScheduler.Process();

            _entry.Field = 2;
            _entry.WhileComputingCursor = () => OnAnotherThread(TestScheduler.Process);
            int fetch = _entry.Cursor;
            TestScheduler.Process();

            seen.Should().Be(2);
        }

        [TestMethod]
        public void DirectSubscriberIsNotifiedOnceWhenNothingReadsDuringTheUpdate()
        {
            int count = 0;
            _entry.SubscribeToCursor(cursor => count++);
            TestScheduler.Process();

            _entry.Field = 2;
            int fetch = _entry.Cursor;
            TestScheduler.Process();

            count.Should().Be(2);
        }

        [TestMethod]
        public void ReaderIsOutOfDateWhenPrecedentIsInvalidatedBeforeItIsRecorded()
        {
            // The other reader is invalidated after the cursor finishes, and before
            // the displayed cursor is recorded as a dependent of the cursor.
            var otherReader = new Computed<int>(() => _entry.Cursor);
            _entry.WhileComputingCursor = () => OnAnotherThread(() => { int read = otherReader.Value; });
            bool changed = false;
            otherReader.Invalidated += () =>
            {
                if (!changed)
                {
                    changed = true;
                    OnAnotherThread(() => _entry.Field = 2);
                }
            };

            int fetch = _entry.DisplayedCursor;

            changed.Should().BeTrue();
            _entry.DisplayedCursor.Should().Be(2);
        }

        [TestMethod]
        public void ReaderOnAnotherThreadStaysUpToDateWhenPrecedentWasUpToDate()
        {
            int fetch = _entry.Cursor;
            OnAnotherThread(() => fetch = _entry.DisplayedCursor);

            _entry.IsDisplayedCursorUpToDate.Should().BeTrue();
        }

        [TestMethod]
        public void SubscriberToACycleSettles()
        {
            var source = new Observable<int>(1);
            Computed<int> second = null;
            var first = new Computed<int>(() => source.Value + second.Value * 0);
            second = new Computed<int>(() => first.Value);

            int count = 0;
            first.Subscribe(value => { if (++count > 10) Assert.Fail("The cycle never settles."); });
            TestScheduler.Process();

            count.Should().Be(1);
        }

        private static void OnAnotherThread(Action action)
        {
            var thread = new Thread(() => action());
            thread.Start();
            thread.Join();
        }

        private class Entry
        {
            private readonly Observable<int> _field = new Observable<int>(1);
            private readonly Computed<int> _cursor;
            private readonly Computed<int> _displayedCursor;

            public Entry()
            {
                _cursor = new Computed<int>(() =>
                {
                    int field = _field.Value;
                    RunOnce(ref WhileComputingCursor);
                    return field;
                });
                _displayedCursor = new Computed<int>(() =>
                {
                    int cursor = _cursor.Value;
                    RunOnce(ref AfterCursorRead);
                    return cursor;
                });
            }

            // Each hook runs once, in the middle of the computed.
            public Action WhileComputingCursor;
            public Action AfterCursorRead;

            public int Field
            {
                get { return _field.Value; }
                set { _field.Value = value; }
            }

            public int Cursor
            {
                get { return _cursor.Value; }
            }

            public int DisplayedCursor
            {
                get { return _displayedCursor.Value; }
            }

            public bool IsCursorUpToDate
            {
                get { return _cursor.IsUpToDate; }
            }

            public bool IsDisplayedCursorUpToDate
            {
                get { return _displayedCursor.IsUpToDate; }
            }

            public void Subscribe(Action<int> whenChanged)
            {
                _displayedCursor.Subscribe(whenChanged);
            }

            public void SubscribeToCursor(Action<int> whenChanged)
            {
                _cursor.Subscribe(whenChanged);
            }

            private static void RunOnce(ref Action hook)
            {
                Action action = hook;
                hook = null;
                if (action != null)
                    action();
            }
        }
    }
}
