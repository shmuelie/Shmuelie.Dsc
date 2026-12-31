namespace Shmuelie.Dsc.Tools.VisualStudio;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        return VisualStudioHostFactory.Create().RunAsync(args);
    }
}