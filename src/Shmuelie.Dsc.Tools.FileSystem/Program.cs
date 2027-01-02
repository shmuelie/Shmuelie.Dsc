using System.Reflection;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.FileSystem.Handlers;

namespace Shmuelie.Dsc.Tools.FileSystem;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        DscResourceHost host = CreateHost();
        return host.RunAsync(args);
    }

    internal static DscResourceHost CreateHost()
    {
        string version = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion?.Split('+')[0] ?? "1.0.0";

        return new DscResourceHostBuilder("shmuelie-dsc-fs", version)
        {
            Description = "Cross-platform DSC v3 FileSystem resources (Directory, FileCopy, SymbolicLink, TextFile) supporting CLI and JSON-RPC 2.0."
        }
            .AddResource(new DirectoryResourceHandler())
            .AddResource(new FileCopyResourceHandler())
            .AddResource(new SymbolicLinkResourceHandler())
            .AddResource(new TextFileResourceHandler())
            .Build();
    }
}