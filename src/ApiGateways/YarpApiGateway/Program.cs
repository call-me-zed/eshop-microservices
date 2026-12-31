using BuildingBlocks.Logging;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddCentralizedLogging();

// Routes and clusters come from the "ReverseProxy" configuration section.
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseSerilogRequestLogging();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapReverseProxy();

app.Run();
