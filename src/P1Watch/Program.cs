using P1Watch.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
});

builder.Services.AddP1Watch(builder.Configuration);

await builder.Build().RunAsync();
