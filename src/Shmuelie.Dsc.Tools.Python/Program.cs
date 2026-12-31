namespace Shmuelie.Dsc.Tools.Python;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        return PythonHostFactory.Create().RunAsync(args);
    }
}
