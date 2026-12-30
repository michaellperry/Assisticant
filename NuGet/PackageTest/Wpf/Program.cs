// The packages as a WPF application uses them: ForView puts a proxy around a plain view model.
using System;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Assisticant;
using Assisticant.Fields;

public partial class PersonViewModel
{
    [Observable] public partial string? Name { get; set; }
    public string Greeting => $"Hello, {Name}";
    [Command] private void Clear() => Name = null;
    private bool CanClear => Name != null;
}

public static class Program
{
    [STAThread]
    public static void Main()
    {
        ForView.Initialize();
        var person = new PersonViewModel { Name = "Ann" };
        var text = new TextBlock { DataContext = ForView.Wrap(person) };
        text.SetBinding(TextBlock.TextProperty, new Binding("Greeting"));
        var button = new Button { DataContext = text.DataContext };
        button.SetBinding(Button.CommandProperty, new Binding("ClearCommand"));
        Expect("Hello, Ann", text);

        person.Name = "Ben";
        Expect("Hello, Ben", text);

        ICommand clear = button.Command ?? throw new Exception("Failed: the command is not bound");
        clear.Execute(null);
        Expect("Hello, ", text);
        if (clear.CanExecute(null)) throw new Exception("Failed: the command is still enabled");
        Console.WriteLine("OK on " + Environment.Version);
    }

    private static void Expect(string expected, TextBlock text)
    {
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.SystemIdle);
        if (text.Text != expected) throw new Exception($"Failed: expected '{expected}', but the view shows '{text.Text}'");
    }
}
