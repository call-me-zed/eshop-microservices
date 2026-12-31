using Basket.API.Data;
using Basket.API.Models;
using BuildingBlocks.CQRS;
using Discount.Grpc;
using Grpc.Core;

namespace Basket.API.Basket.StoreBasket
{
    public record StoreBasketCommand(ShoppingCart ShoppingCart) : ICommand<StoreBasketResult>;
    public record StoreBasketResult(string Username);

    public class StoreBasketCommandValidator : AbstractValidator<StoreBasketCommand>
    {
        public StoreBasketCommandValidator()
        {
            RuleFor(x => x.ShoppingCart).NotNull().WithMessage("Shopping cart is required.");
            RuleFor(x => x.ShoppingCart.Username).NotEmpty().WithMessage("Username is required.");
        }
    }

    public class StoreBasketHandler(
        IBasketRepository repository,
        DiscountProtoService.DiscountProtoServiceClient discountProto,
        ILogger<StoreBasketHandler> logger)
        : ICommandHandler<StoreBasketCommand, StoreBasketResult>
    {
        public async Task<StoreBasketResult> Handle(StoreBasketCommand command, CancellationToken cancellationToken)
        {
            var shoppingCart = command.ShoppingCart;
            await ApplyDiscounts(shoppingCart, cancellationToken);
            await repository.StoreBasket(shoppingCart, cancellationToken);
            return new StoreBasketResult(shoppingCart.Username);
        }

        // Calls Discount.Grpc for each item and deducts the coupon amount from its price.
        // If the discount service is unavailable, the basket is stored at full price.
        private async Task ApplyDiscounts(ShoppingCart cart, CancellationToken cancellationToken)
        {
            foreach (var item in cart.Items)
            {
                try
                {
                    var coupon = await discountProto.GetDiscountAsync(
                        new GetDiscountRequest { ProductName = item.ProductName },
                        cancellationToken: cancellationToken);

                    item.Price = Math.Max(0, item.Price - coupon.Amount);
                }
                catch (RpcException ex) when (ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded)
                {
                    logger.LogWarning(ex, "Discount service unavailable; storing {ProductName} without discount", item.ProductName);
                }
            }
        }
    }
}
