using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.Store;

DscResourceHost host = StoreHostFactory.Create();
return await host.RunAsync(args).ConfigureAwait(false);