using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;

namespace BuildingBlocks.Logging;

public static class LoggingExtensions
{
    /// <summary>
    /// Replaces the default logging providers with Serilog, writing to the console and to a
    /// central Seq server (<c>Seq:ServerUrl</c>, default http://localhost:5341).
    /// Every event carries an <c>Application</c> property, plus <c>TraceId</c>/<c>SpanId</c>
    /// from the current Activity, so one request can be followed across services.
    /// Levels can be tuned from the <c>Serilog</c> configuration section.
    /// </summary>
    public static IHostApplicationBuilder AddCentralizedLogging(this IHostApplicationBuilder builder)
    {
        var seqUrl = builder.Configuration["Seq:ServerUrl"] ?? "http://localhost:5341";
        var applicationName = builder.Environment.ApplicationName;

        builder.Services.AddSerilog((services, config) => config
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", applicationName)
            .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
            .WriteTo.Console(outputTemplate:
                "[{Timestamp:HH:mm:ss} {Level:u3}] [{Application}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .WriteTo.Seq(seqUrl));

        return builder;
    }
}
