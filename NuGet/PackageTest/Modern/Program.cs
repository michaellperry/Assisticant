// The packages as a .NET MAUI application uses them: no proxy, everything generated.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Assisticant;
using Assisticant.Collections;
using Assisticant.Fields;

var updates = new Queue<Action>();
UpdateScheduler.Initialize(updates.Enqueue);

var team = new TeamViewModel();
var changed = new List<string?>();
team.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
Check(team.Title == "0 members" && !team.InviteCommand.CanExecute("x"), "starts closed");

team.IsOpen = true;
Check(team.InviteCommand.CanExecute("Ben"), "opens");
await team.InviteCommand.ExecuteAsync("Ben");
while (updates.Count > 0) updates.Dequeue()();
Check(team.Members.SequenceEqual(["Ben"]) && team.Title == "1 members", "invites");
Check(changed.Contains("Title"), "notifies");

var waiting = team.WaitCommand.ExecuteAsync();
team.CancelWaitCommand.Execute(null);
try { await waiting; Check(false, "cancels"); } catch (OperationCanceledException) { }
Console.WriteLine("OK");

static void Check(bool condition, string what)
{
    if (!condition) throw new Exception("Failed: " + what);
}

[NotifyPropertyChanged]
public partial class TeamViewModel
{
    private readonly ObservableList<string> members = new();

    [Observable] public partial bool IsOpen { get; set; }
    [Computed] private IEnumerable<string> ComputeMembers() => members;
    [Computed] private string ComputeTitle() => $"{members.Count} members";

    [Command] private async Task Invite(string name) { await Task.Yield(); members.Add(name); }
    private bool CanInvite => IsOpen;
    [Command] private Task Wait(CancellationToken cancel) => Task.Delay(Timeout.Infinite, cancel);
}
