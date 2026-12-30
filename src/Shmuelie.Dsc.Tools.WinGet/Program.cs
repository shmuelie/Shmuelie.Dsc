using Shmuelie.Dsc.Tools.WinGet;

return await WinGetHostFactory.Create().RunAsync(args).ConfigureAwait(false);