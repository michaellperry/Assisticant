using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Assisticant;
using Assisticant.Collections;
using Assisticant.Fields;

namespace Library;

public partial class Contact
{
    [Observable] public partial string Name { get; set; }
}

public class AddressBook
{
    // Public, so that an application names an Assisticant type it gets through this library.
    public ObservableList<Contact> Contacts { get; } = new();
}

/// <summary>For WPF, which puts ForView around it.</summary>
public class AddressBookSummary
{
    private readonly AddressBook book;

    public AddressBookSummary(AddressBook book) => this.book = book;

    public string Title => $"{book.Contacts.Count} contacts: {string.Join(", ", book.Contacts.Select(c => c.Name))}";
}

/// <summary>For an application without ForView, as .NET MAUI and WinUI are.</summary>
[NotifyPropertyChanged]
public partial class AddressBookViewModel
{
    private readonly AddressBook book;

    public AddressBookViewModel(AddressBook book) => this.book = book;

    [Computed] private IEnumerable<string> ComputeNames() => book.Contacts.Select(c => c.Name);
    [Computed] private string ComputeTitle() => $"{book.Contacts.Count} contacts";

    [Command] private async Task Add(string name) { await Task.Yield(); book.Contacts.Add(new Contact { Name = name }); }
}
