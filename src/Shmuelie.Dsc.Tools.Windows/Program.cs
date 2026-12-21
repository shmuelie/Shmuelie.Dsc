using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.Windows;

DscResourceHost host = WindowsHostFactory.Create();
return await host.RunAsync(args).ConfigureAwait(false);