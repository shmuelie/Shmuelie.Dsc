namespace Shmuelie.Dsc.Tools.GitHub;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        return GitHubHostFactory.Create().RunAsync(args);
    }
}
