using Discord2.MouseMovementLibraries.RP2040Support;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Discord2
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : System.Windows.Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            ConfigureRP2040NativePaths();
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            RP2040Mouse.Close();
            base.OnExit(e);
        }

        private static void ConfigureRP2040NativePaths()
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string currentDirectory = Directory.GetCurrentDirectory();

            string[] candidatePaths =
            [
                baseDirectory,
                Path.Combine(baseDirectory, "bin"),
                currentDirectory,
                Path.Combine(currentDirectory, "rp2040(firmware)", "g305", "rp2040_host_dll", "x64", "Release")
            ];

            string existingPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            List<string> pathParts = existingPath.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();

            foreach (string candidatePath in candidatePaths)
            {
                if (!Directory.Exists(candidatePath))
                {
                    continue;
                }

                if (!pathParts.Any(existing => string.Equals(existing, candidatePath, StringComparison.OrdinalIgnoreCase)))
                {
                    pathParts.Insert(0, candidatePath);
                }
            }

            Environment.SetEnvironmentVariable("PATH", string.Join(';', pathParts));
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            RP2040Mouse.Close();
        }
    }
}