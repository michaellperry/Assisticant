using System;

namespace Assisticant.Commands
{
    internal static class CommandParameter
    {
        /// <summary>
        /// Whether a view's parameter can be passed to a method that takes a T. A view asks
        /// with null before its parameter is bound, which no value type can accept.
        /// </summary>
        public static bool Fits<T>(object parameter)
        {
            return parameter is T || (parameter == null && default(T) == null);
        }

        public static T Convert<T>(object parameter)
        {
            if (!Fits<T>(parameter))
                throw new ArgumentException(string.Format(
                    "The command takes a parameter of type {0}, but was given {1}.",
                    typeof(T), parameter == null ? "null" : parameter.GetType().ToString()),
                    nameof(parameter));
            return (T)parameter;
        }
    }
}
