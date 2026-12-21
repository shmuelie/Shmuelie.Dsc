using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.DevTools;

DscResourceHost host = DevToolsHostFactory.Create();
return await host.RunAsync(args).ConfigureAwait(false);