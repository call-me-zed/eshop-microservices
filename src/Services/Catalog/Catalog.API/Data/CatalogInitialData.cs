using Catalog.API.Models;
using Marten.Schema;

namespace Catalog.API.Data
{
    public class CatalogInitialData : IInitialData
    {
        public async Task Populate(IDocumentStore store, CancellationToken cancellation)
        {
            using var session = store.LightweightSession();

            if (await session.Query<Product>().AnyAsync(cancellation))
                return;

            session.Store<Product>(GetpreconfiguredProducts());
            await session.SaveChangesAsync(cancellation);
        }

        private static IEnumerable<Product> GetpreconfiguredProducts() =>
        [
            new() {
                Id = Guid.NewGuid(),
                Name = "IPhone X",
                Description = "This phone is the company's biggest change to its flagship smartphone in years. It includes a borderless.",
                Price = 950.00M,
                Categories = ["Smart Phone"],
                ImageFile = "product-1.png"
            },
            new() {
                Id = Guid.NewGuid(),
                Name = "Samsung 10",
                Description = "This phone is the company's biggest change to its flagship smartphone in years. It includes a borderless.",
                Price = 840.00M,
                Categories = ["Smart Phone"],
                ImageFile = "product-2.png"
            }
        ];
    }
}