using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Assisticant.Commands
{
    /// <summary>
    /// A command that finishes some time after it starts. It cannot be started again until then.
    /// </summary>
    public interface IAsyncCommand : ICommand, INotifyPropertyChanged
    {
        /// <summary>
        /// Whether the command has started and not yet finished. A computed that reads this
        /// depends upon it, and a view can bind to it directly.
        /// </summary>
        bool IsRunning { get; }

        /// <summary>
        /// Start the command. Call this on the UI thread. The task completes, or fails, as
        /// the command's method does. It fails if the command is already running.
        /// </summary>
        Task ExecuteAsync();
    }

    /// <summary>
    /// A command that takes a parameter, and finishes some time after it starts. It cannot be
    /// started again until then, even with a different parameter.
    /// </summary>
    public interface IAsyncCommand<T> : ICommand, INotifyPropertyChanged
    {
        /// <summary>
        /// Whether the command has started and not yet finished. A computed that reads this
        /// depends upon it, and a view can bind to it directly.
        /// </summary>
        bool IsRunning { get; }

        /// <summary>
        /// Start the command. Call this on the UI thread. The task completes, or fails, as
        /// the command's method does. It fails if the command is already running.
        /// </summary>
        Task ExecuteAsync(T parameter);
    }
}
