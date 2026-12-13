using P1Watch.DependencyInjection;

// Read appsettings*.json from the app's own folder rather than the working directory: a Windows service
// starts in C:\Windows\System32. In Docker and `dotnet run` this is /app or bin/, which hold the same files.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
});

// No-op unless started by the Windows Service Control Manager; then it reports service status and logs
// to the Windows Event Log (source "P1Watch").
builder.Services.AddWindowsService(options => options.ServiceName = "P1Watch");

builder.Services.AddP1Watch(builder.Configuration);

await builder.Build().RunAsync();
