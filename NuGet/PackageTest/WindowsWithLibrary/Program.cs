// A Windows application, without WPF, that uses a library's view models and names their
// Assisticant types itself.
using System;
using System.Collections.Generic;
using System.Linq;
using Assisticant;
using Assisticant.Collections;
using Assisticant.Commands;
using Library;

var updates = new Queue<Action>();
UpdateScheduler.Initialize(updates.Enqueue);

var book = new AddressBook();
var viewModel = new AddressBookViewModel(book);
var changed = new List<string?>();
viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
Check(viewModel.Title == "0 contacts", "starts empty");

IAsyncCommand<string> add = viewModel.AddCommand;
await add.ExecuteAsync("Ann");
while (updates.Count > 0) updates.Dequeue()();
ObservableList<Contact> contacts = book.Contacts;
Check(contacts.Single().Name == "Ann" && viewModel.Names.SequenceEqual(["Ann"]), "adds");
Check(viewModel.Title == "1 contacts" && changed.Contains("Title"), "notifies");
Console.WriteLine("OK on " + Environment.Version);

static void Check(bool condition, string what)
{
    if (!condition) throw new Exception("Failed: " + what);
}
