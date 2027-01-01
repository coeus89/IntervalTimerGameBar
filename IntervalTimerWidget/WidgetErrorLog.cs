using System;
using System.IO;
using Windows.Storage;

namespace IntervalTimerWidget
{
    /// <summary>
    /// Best-effort local log so a Game Bar widget crash can be diagnosed after the fact.
    /// Written to <c>LocalFolder\widget-error.log</c>.
    /// </summary>
    internal static class WidgetErrorLog
    {
        private static readonly object Gate = new object();

        public static void Write(string context, Exception ex)
        {
            try
            {
                var line = DateTime.UtcNow.ToString("o") + " [" + context + "] " +
                           (ex == null ? "(no exception)" : ex.ToString()) + Environment.NewLine;
                lock (Gate)
                {
                    var path = Path.Combine(ApplicationData.Current.LocalFolder.Path, "widget-error.log");
                    File.AppendAllText(path, line);
                }
            }
            catch
            {
                // Logging must never take the widget down.
            }
        }

        public static void Write(string context, string message)
        {
            Write(context, new Exception(message ?? string.Empty));
        }
    }
}
