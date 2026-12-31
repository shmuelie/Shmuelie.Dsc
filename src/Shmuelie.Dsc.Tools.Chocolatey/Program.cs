namespace Shmuelie.Dsc.Tools.Chocolatey;

internal static class Program
{
    public static Task<int> Main(string[] args)
    {
        return ChocolateyHostFactory.Create().RunAsync(args);
    }
}