namespace Shmuelie.Dsc.Tools.Copilot;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        return CopilotHostFactory.Create().RunAsync(args);
    }
}
