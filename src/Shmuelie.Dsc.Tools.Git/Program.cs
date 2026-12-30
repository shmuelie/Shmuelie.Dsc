using Shmuelie.Dsc.Tools.Git;

if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GIT_TERMINAL_PROMPT")))
{
    Environment.SetEnvironmentVariable("GIT_TERMINAL_PROMPT", "0");
}

return await GitHostFactory.Create().RunAsync(args).ConfigureAwait(false);