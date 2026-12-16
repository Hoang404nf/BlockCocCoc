using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

IHost host = Host.CreateDefaultBuilder(args)
    .UseWindowsService(options =>
    {
        options.ServiceName = "Block CocCoc Service";
    })
    .ConfigureLogging(logging =>
    {   if (OperatingSystem.IsWindows()){
            logging.AddEventLog(settings =>
            {
                if (OperatingSystem.IsWindows()){
                    settings.SourceName = "BlockCocCocService";
                }
            }); 
        }
    })
    .ConfigureServices(services =>
    {
        services.AddHostedService<BlockCocCocWorker.Worker>();
    })
    .Build();

await host.RunAsync();
