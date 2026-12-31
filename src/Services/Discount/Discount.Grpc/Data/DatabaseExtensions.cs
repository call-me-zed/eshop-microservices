using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Data;

public static class DatabaseExtensions
{
    /// <summary>Creates the SQLite database and its seed data if it does not exist yet.</summary>
    public static IApplicationBuilder UseDiscountDatabase(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DiscountContext>();
        context.Database.EnsureCreated();
        return app;
    }
}
