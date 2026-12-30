using System;
using System.Threading;
using System.Threading.Tasks;
using Assisticant.Fields;

namespace Assisticant.SourceGenerators.Demo
{
    // Commands that wait for a server, and commands that take the view's
    // CommandParameter. The server is injected so that Program.cs decides when it answers.
    [NotifyPropertyChanged]
    public partial class InviteViewModel
    {
        private readonly Roster _roster;
        private readonly Func<Task> _server;

        public InviteViewModel(Roster roster, Func<Task> server)
        {
            _roster = roster;
            _server = server;
        }

        [Observable] public partial bool IsClosed { get; set; }

        // The command is disabled while it runs, and while CanInvite says so.
        // CanInvite takes no parameter, though Invite does.
        [Command] private async Task Invite(string name)
        {
            await _server();
            _roster.People.Add(new Person { Name = name });
        }
        private bool CanInvite() => !IsClosed;

        [Command] private async Task Refresh() => await _server();

        // The condition can be a property, here one that [Computed] generates.
        [Computed] private bool ComputeCanRefresh() => !IsClosed;

        // The command supplies the token. This also generates CancelImportCommand.
        [Command] private async Task Import(string path, CancellationToken cancel)
        {
            await Task.Delay(Timeout.Infinite, cancel);
            _roster.People.Add(new Person { Name = path });
        }

        // Overloaded, and with a token but no parameter from the view.
        [Command] private Task Export(CancellationToken cancel) => Task.Delay(Timeout.Infinite, cancel);
        private Task Export() => Export(CancellationToken.None);

        private bool CanExport => !IsClosed;

        // Void, with a parameter that a view may leave null.
        [Command] private void SetNickname(string? nickname) => _roster.People[0].Nickname = nickname;

        // Depends on the command itself, so a view can show a spinner.
        [Computed] private string ComputeStatus() => InviteCommand.IsRunning ? "Inviting" : "Ready";
    }
}
