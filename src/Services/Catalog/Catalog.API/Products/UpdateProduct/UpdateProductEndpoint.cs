namespace Catalog.API.Products.UpdateProduct
{
    public record UpdateProductRequest(string Name, List<string> Categories, string Description, string ImageFile, decimal Price);
    public class UpdateProductEndpoint : ICarterModule
    {
        public void AddRoutes(IEndpointRouteBuilder app)
        {
            app.MapPut("/products/{id:guid}", async (Guid id, UpdateProductRequest request, ISender sender) =>
            {
                var command = new UpdateProductCommand(id, request.Name, request.Categories, request.Description, request.ImageFile, request.Price);
                var result = await sender.Send(command);
                return result.IsSuccess ? Results.Ok(result) : Results.NotFound();
            })
            .WithName("UpdateProduct")
            .Produces<UpdateProductResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .WithSummary("Updates a product")
            .WithDescription("Updates an existing product with the specified details.");
        }
    }
}
