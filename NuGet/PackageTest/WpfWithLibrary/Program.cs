// A WPF application that puts ForView around a library's view model, and names the library's
// Assisticant types itself.
using System;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Assisticant;
using Assisticant.Collections;
using Library;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        ForView.Initialize();
        var book = new AddressBook();
        var text = new TextBlock { DataContext = ForView.Wrap(new AddressBookSummary(book)) };
        text.SetBinding(TextBlock.TextProperty, new Binding("Title"));
        Expect("0 contacts: ", text);

        ObservableList<Contact> contacts = book.Contacts;
        contacts.Add(new Contact { Name = "Ann" });
        Expect("1 contacts: Ann", text);

        contacts[0].Name = "Ben";
        Expect("1 contacts: Ben", text);
        Console.WriteLine("OK on " + Environment.Version);
    }

    private static void Expect(string expected, TextBlock text)
    {
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
        if (text.Text != expected) throw new Exception($"Failed: expected '{expected}', but the view shows '{text.Text}'");
    }
}
