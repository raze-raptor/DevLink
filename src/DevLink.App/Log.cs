using System.IO;
using System.Text.RegularExpressions;

namespace DevLink.App;

/// <summary>
/// Local diagnostic log at %LOCALAPPDATA%\DevLink\devlink.log. Never sent anywhere.
/// IP addresses and auth headers are redacted before writing so logs are safe to attach to issues.
/// </summary>
public static partial class Log
{
    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DevLink", "devlink.log");
    static readonly object Gate = new();

    public static string Directory => Path.GetDirectoryName(FilePath)!;

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 1_000_000) File.Move(FilePath, FilePath + ".old", true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {Redact(message)}{Environment.NewLine}");
            }
        }
        catch (IOException) { }
    }

    public static string Redact(string s) => Basic().Replace(Ipv4().Replace(s, "x.x.x.x"), "Basic ***");

    [GeneratedRegex(@"\b\d{1,3}(\.\d{1,3}){3}\b")] private static partial Regex Ipv4();
    [GeneratedRegex(@"Basic\s+[A-Za-z0-9+/=]+")] private static partial Regex Basic();
}
