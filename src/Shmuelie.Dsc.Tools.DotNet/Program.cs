using Shmuelie.Dsc.Tools.DotNet;

return await DotNetHostFactory.Create().RunAsync(args).ConfigureAwait(false);