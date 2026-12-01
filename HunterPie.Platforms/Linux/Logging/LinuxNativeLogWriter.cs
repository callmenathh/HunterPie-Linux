using HunterPie.Platforms.Common.Logging;

namespace HunterPie.Platforms.Linux.Logging;

internal class LinuxNativeLogWriter : INativeLogWriter
{
    private static readonly object Lock = new();

    private enum LogType
    {
        Benchmark = ConsoleColor.Gray,
        Debug = ConsoleColor.DarkGreen,
        Warning = ConsoleColor.DarkYellow,
        Error = ConsoleColor.DarkRed,
        Info = ConsoleColor.DarkCyan,
        Native = ConsoleColor.Magenta
    }

    // On Linux the app is started from a terminal (or its output goes to the journal), nothing to allocate.
    public void CreateTerminal() { }

    public void Debug(string message) => Write(LogType.Debug, message);
    public void Info(string message) => Write(LogType.Info, message);
    public void Warning(string message) => Write(LogType.Warning, message);
    public void Native(string message) => Write(LogType.Native, message);
    public void Error(string message) => Write(LogType.Error, message);
    public void Benchmark(string message) => Write(LogType.Benchmark, message);

    private static void Write(LogType type, string message)
    {
        lock (Lock)
        {
            TextWriter output = type == LogType.Error ? Console.Error : Console.Out;
            Console.ForegroundColor = ConsoleColor.DarkMagenta;
            output.Write($"[{DateTime.Now.ToLongTimeString()}]");
            Console.ForegroundColor = (ConsoleColor)type;
            output.Write($"[{type.ToString().ToUpper()}] ");
            Console.ResetColor();
            output.WriteLine(message);
        }
    }
}
