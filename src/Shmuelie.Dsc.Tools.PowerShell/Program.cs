using Shmuelie.Dsc.Tools.PowerShell;

return await PowerShellHostFactory.Create().RunAsync(args).ConfigureAwait(false);