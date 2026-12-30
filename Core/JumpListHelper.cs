using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Shell;

namespace ModernFlyouts.Core
{
    /// <summary>
    /// Registers Windows Taskbar JumpList tasks for quick access to Settings, Flyout,
    /// Position Reset, and Safe Exit (inspired by ModernFlyouts JumpListHelper, MIT License).
    /// </summary>
    public static class JumpListHelper
    {
        public const string ArgSettings = "/settings";
        public const string ArgShow = "/show";
        public const string ArgRestore = "/restore";
        public const string ArgExit = "/exit-safe";

        public static string ResolveExecutablePath()
        {
            try
            {
                using (var proc = Process.GetCurrentProcess())
                {
                    if (proc.MainModule != null && !string.IsNullOrWhiteSpace(proc.MainModule.FileName))
                    {
                        return proc.MainModule.FileName;
                    }
                }
            }
            catch { }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SwiftFlyouts.exe");
        }

        public static string NormalizeCommandArgument(string arg)
        {
            if (string.IsNullOrWhiteSpace(arg)) return string.Empty;
            string trimmed = arg.Trim().ToLowerInvariant();
            if (trimmed == ArgSettings || trimmed == "--settings") return ArgSettings;
            if (trimmed == ArgShow || trimmed == "--show") return ArgShow;
            if (trimmed == ArgRestore || trimmed == "--restore") return ArgRestore;
            if (trimmed == ArgExit || trimmed == "--exit-safe") return ArgExit;
            return string.Empty;
        }

        public static void CreateJumpList()
        {
            try
            {
                string appPath = ResolveExecutablePath();
                if (string.IsNullOrWhiteSpace(appPath)) return;

                var jumpList = new JumpList();

                jumpList.JumpItems.Add(new JumpTask
                {
                    Title = LocalizationManager.Get("TrayShow"),
                    Description = "Show the Audio & Media flyout",
                    ApplicationPath = appPath,
                    Arguments = ArgShow,
                    IconResourcePath = appPath,
                    IconResourceIndex = 0
                });

                jumpList.JumpItems.Add(new JumpTask
                {
                    Title = LocalizationManager.Get("TraySettings"),
                    Description = "Open SwiftFlyouts Settings",
                    ApplicationPath = appPath,
                    Arguments = ArgSettings,
                    IconResourcePath = appPath,
                    IconResourceIndex = 0
                });

                jumpList.JumpItems.Add(new JumpTask
                {
                    Title = LocalizationManager.Get("ResetPosBtn"),
                    Description = "Reset flyout position to default",
                    ApplicationPath = appPath,
                    Arguments = ArgRestore,
                    IconResourcePath = appPath,
                    IconResourceIndex = 0
                });

                jumpList.JumpItems.Add(new JumpTask
                {
                    Title = LocalizationManager.Get("TrayExit"),
                    Description = "Exit SwiftFlyouts safely",
                    ApplicationPath = appPath,
                    Arguments = ArgExit,
                    IconResourcePath = appPath,
                    IconResourceIndex = 0
                });

                jumpList.Apply();
            }
            catch (Exception ex)
            {
                Logger.Warning("JumpListHelper.CreateJumpList", ex);
            }
        }
    }
}
