using System;
using System.IO;
using System.Text;

namespace ModernFlyouts.Core
{
    public static class Logger
    {
        private const long MaxLogBytes = 512 * 1024;
        private static readonly object Gate = new object();
        private static readonly string LogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ModernFlyoutsClone");

        public static string LogPath
        {
            get { return Path.Combine(LogDir, "error.log"); }
        }

        public static void Error(string context, Exception ex)
        {
            Write("ERROR", context + (ex != null ? ": " + ex : string.Empty));
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (Gate)
                {
                    if (!Directory.Exists(LogDir)) Directory.CreateDirectory(LogDir);

                    var fi = new FileInfo(LogPath);
                    if (fi.Exists && fi.Length > MaxLogBytes)
                    {
                        string old = LogPath + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(LogPath, old);
                    }

                    File.AppendAllText(
                        LogPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + message + Environment.NewLine,
                        Encoding.UTF8);
                }
            }
            catch
            {
                // Logging must never throw
            }
        }
    }
}
