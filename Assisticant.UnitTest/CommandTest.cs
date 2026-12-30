using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Assisticant.Commands;
using Assisticant.Fields;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Assisticant.UnitTest
{
    [TestClass]
    public class CommandTest
    {
        // What a view model looks like once [Command] has generated its properties.
        private class Album
        {
            private readonly Observable<string> _name = new Observable<string>("");
            private readonly Observable<string> _caption = new Observable<string>("");
            private readonly Computed<bool> _isBusy;

            public Album()
            {
                Save = new GeneratedAsyncCommand(() => Work(null), () => Name != "");
                Add = new GeneratedAsyncCommand<string>(Work, null);
                Remove = new GeneratedAsyncCommand<int>(index => Work(index.ToString()), null);
                Rename = new GeneratedCommand<string>(name => Name = name, () => Caption != "locked");
                _isBusy = new Computed<bool>(() => Save.IsRunning);
            }

            public string Name { get { return _name.Value; } set { _name.Value = value; } }
            public string Caption { get { return _caption.Value; } set { _caption.Value = value; } }
            public bool IsBusy { get { return _isBusy.Value; } }

            public GeneratedAsyncCommand Save { get; }
            public GeneratedAsyncCommand<string> Add { get; }
            public GeneratedAsyncCommand<int> Remove { get; }
            public GeneratedCommand<string> Rename { get; }

            public List<string> Started { get; } = new List<string>();
            public TaskCompletionSource<bool> Server { get; set; } = new TaskCompletionSource<bool>();

            private async Task Work(string parameter)
            {
                Started.Add(parameter);
                await Server.Task;
            }
        }

        // Stands in for the UI thread: it keeps what an async void method leaves behind.
        private class Context : SynchronizationContext
        {
            private readonly Queue<Action> _posted = new Queue<Action>();
            public override void Post(SendOrPostCallback callback, object state) { _posted.Enqueue(() => callback(state)); }
            public void Process() { while (_posted.Count > 0) _posted.Dequeue()(); }
        }

        private Album _album;

        [TestInitialize]
        public void Initialize()
        {
            TestScheduler.Reset();
            _album = new Album { Name = "Hiking" };
        }

        private static List<bool> Watch(ICommand command, object parameter = null)
        {
            var answers = new List<bool>();
            command.CanExecuteChanged += (s, e) => answers.Add(command.CanExecute(parameter));
            command.CanExecute(parameter);
            return answers;
        }

        [TestMethod]
        public async Task CommandIsDisabledUntilItFinishes()
        {
            var answers = Watch(_album.Save);

            var saving = _album.Save.ExecuteAsync();
            TestScheduler.Process();
            answers.Should().Equal(false);

            _album.Server.SetResult(true);
            await saving;
            TestScheduler.Process();
            answers.Should().Equal(false, true);
        }

        [TestMethod]
        public async Task ComputedDependsUponIsRunning()
        {
            _album.IsBusy.Should().BeFalse();
            var saving = _album.Save.ExecuteAsync();
            _album.IsBusy.Should().BeTrue();
            _album.Server.SetResult(true);
            await saving;
            _album.IsBusy.Should().BeFalse();
        }

        [TestMethod]
        public async Task ViewIsToldWhenIsRunningChanges()
        {
            var values = new List<bool>();
            _album.Save.PropertyChanged += (s, e) =>
            {
                e.PropertyName.Should().Be("IsRunning");
                values.Add(_album.Save.IsRunning);
            };

            var saving = _album.Save.ExecuteAsync();
            values.Should().BeEmpty();
            TestScheduler.Process();
            _album.Server.SetResult(true);
            await saving;
            TestScheduler.Process();
            values.Should().Equal(true, false);
        }

        [TestMethod]
        public void SecondClickDoesNothingWhileRunning()
        {
            _album.Save.Execute(null);
            _album.Save.Execute(null);
            _album.Started.Should().HaveCount(1);
        }

        [TestMethod]
        public async Task SecondCallerLearnsThatTheCommandIsRunning()
        {
            var first = _album.Add.ExecuteAsync("Ben");
            try
            {
                await _album.Add.ExecuteAsync("Carol");
                Assert.Fail("The second call should have failed.");
            }
            catch (InvalidOperationException) { }

            _album.Started.Should().Equal("Ben");
            _album.Add.IsRunning.Should().BeTrue();
            _album.Server.SetResult(true);
            await first;
        }

        [TestMethod]
        public async Task CallerReceivesTheExceptionAndCanTryAgain()
        {
            _album.Server.SetException(new TimeoutException());
            try
            {
                await _album.Save.ExecuteAsync();
                Assert.Fail("The exception should have reached the caller.");
            }
            catch (TimeoutException) { }

            _album.Save.IsRunning.Should().BeFalse();
            _album.Save.CanExecute(null).Should().BeTrue();
        }

        [TestMethod]
        public void ExceptionFromAClickReachesTheUIThread()
        {
            var original = SynchronizationContext.Current;
            var context = new Context();
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                _album.Save.Execute(null);
                _album.Server.SetException(new TimeoutException());
                try
                {
                    context.Process();
                    Assert.Fail("The exception should have reached the UI thread.");
                }
                catch (TimeoutException) { }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(original);
            }
            _album.Save.IsRunning.Should().BeFalse();
        }

        [TestMethod]
        public void CommandResumesOnTheUIThread()
        {
            var original = SynchronizationContext.Current;
            var context = new Context();
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                _album.Save.Execute(null);
                Task.Run(() => _album.Server.SetResult(true)).Wait();
                _album.Save.IsRunning.Should().BeTrue();
                context.Process();
                _album.Save.IsRunning.Should().BeFalse();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(original);
            }
        }

        [TestMethod]
        public void ConditionStillApplies()
        {
            var answers = Watch(_album.Save);
            _album.Name = "";
            TestScheduler.Process();
            answers.Should().Equal(false);
        }

        [TestMethod]
        public void UnrelatedChangeDoesNotNotify()
        {
            var answers = Watch(_album.Save);
            _album.Caption = "Summer";
            TestScheduler.Process();
            answers.Should().BeEmpty();
        }

        [TestMethod]
        public void ParameterReachesTheMethod()
        {
            _album.Rename.Execute("Garden");
            _album.Name.Should().Be("Garden");
            _album.Add.Execute("Ben");
            _album.Started.Should().Equal("Ben");
        }

        [TestMethod]
        public void ConditionAppliesToACommandWithAParameter()
        {
            var answers = Watch(_album.Rename, "Garden");
            _album.Caption = "locked";
            TestScheduler.Process();
            answers.Should().Equal(false);
        }

        [TestMethod]
        public void CommandIsDisabledUntilItsValueParameterIsBound()
        {
            _album.Remove.CanExecute(null).Should().BeFalse();
            _album.Remove.CanExecute(3).Should().BeTrue();
            _album.Add.CanExecute(null).Should().BeTrue();
        }

        [TestMethod]
        public void ParameterOfTheWrongTypeIsRefused()
        {
            _album.Rename.CanExecute(3).Should().BeFalse();
            try
            {
                _album.Rename.Execute(3);
                Assert.Fail("The parameter should have been refused.");
            }
            catch (ArgumentException) { }
            _album.Name.Should().Be("Hiking");
        }
    }
}
