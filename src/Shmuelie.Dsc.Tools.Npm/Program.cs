namespace Shmuelie.Dsc.Tools.Npm;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        return NpmHostFactory.Create().RunAsync(args);
    }
}