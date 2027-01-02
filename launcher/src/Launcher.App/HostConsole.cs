using System.Runtime.InteropServices;
using System.Text;

namespace TopSpin4.Launcher;

/// <summary>
/// Somewhere for <c>--setup</c> and <c>--play</c> to write. The Launcher is a GUI exe and has no console of its own: a pipe
/// or file the caller gave is used as it is, otherwise the terminal that started it. The text is UTF-8 without a mark,
/// as RecompLauncher reads it.
/// </summary>
internal static partial class HostConsole
{
    private const int AttachParentProcess = -1;
    private const int StdOutputHandle = -11;

    public static void Attach()
    {
        if (!OperatingSystem.IsWindows()) return;
        if (GetStdHandle(StdOutputHandle) is 0 or -1) AttachConsole(AttachParentProcess);
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int processId);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);
}
