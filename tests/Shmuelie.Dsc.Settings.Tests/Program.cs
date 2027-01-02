using System.Text;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Settings.Tests;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["--settings-worker", string path, string iterations])
        {
            JsonSettingsFileStore store = new(path);
            for (int i = 0; i < int.Parse(iterations); i++)
            {
                store.Update(document =>
                {
                    int count = document["count"]?.GetValue<int>() ?? 0;
                    Thread.Sleep(2);
                    document["count"] = count + 1;
                    return document;
                });
            }

            return 0;
        }

        if (args is ["--settings-abandon", string abandonedPath])
        {
            string canonical = Path.GetFullPath(abandonedPath).ToUpperInvariant();
            using Mutex mutex = new(false, @"Local\Shmuelie.Dsc.JsonSettings." +
                DscFileUtilities.ComputeSha256Hex(Encoding.UTF8.GetBytes(canonical)));
            mutex.WaitOne();
            Console.WriteLine("locked");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
        }

        return args.Any(arg => arg is "--server" or "--internal-msbuild-node")
            ? await Xunit.MicrosoftTestingPlatform.TestPlatformTestFramework.RunAsync(args, SelfRegisteredExtensions.AddSelfRegisteredExtensions)
            : await Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(args);
    }
}