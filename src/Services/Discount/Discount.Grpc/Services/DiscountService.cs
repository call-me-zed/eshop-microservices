using Discount.Grpc.Data;
using Discount.Grpc.Models;
using Grpc.Core;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Discount.Grpc.Services;

public class DiscountService(DiscountContext dbContext, ILogger<DiscountService> logger)
    : DiscountProtoService.DiscountProtoServiceBase
{
    public override async Task<CouponModel> GetDiscount(GetDiscountRequest request, ServerCallContext context)
    {
        var coupon = await dbContext.Coupons
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ProductName == request.ProductName, context.CancellationToken)
            ?? new Coupon { ProductName = request.ProductName, Description = "No Discount", Amount = 0 };

        logger.LogInformation("Discount retrieved for {ProductName}: {Amount}", coupon.ProductName, coupon.Amount);
        return coupon.Adapt<CouponModel>();
    }

    public override async Task<CouponModel> CreateDiscount(CreateDiscountRequest request, ServerCallContext context)
    {
        var coupon = ValidCoupon(request.Coupon);
        coupon.Id = 0;

        if (await dbContext.Coupons.AnyAsync(c => c.ProductName == coupon.ProductName, context.CancellationToken))
            throw new RpcException(new Status(StatusCode.AlreadyExists,
                $"A discount for '{coupon.ProductName}' already exists."));

        dbContext.Coupons.Add(coupon);
        await dbContext.SaveChangesAsync(context.CancellationToken);

        logger.LogInformation("Discount created for {ProductName}: {Amount}", coupon.ProductName, coupon.Amount);
        return coupon.Adapt<CouponModel>();
    }

    public override async Task<CouponModel> UpdateDiscount(UpdateDiscountRequest request, ServerCallContext context)
    {
        var update = ValidCoupon(request.Coupon);

        var coupon = await dbContext.Coupons
            .FirstOrDefaultAsync(c => c.ProductName == update.ProductName, context.CancellationToken)
            ?? throw new RpcException(new Status(StatusCode.NotFound,
                $"No discount found for '{update.ProductName}'."));

        coupon.Description = update.Description;
        coupon.Amount = update.Amount;
        await dbContext.SaveChangesAsync(context.CancellationToken);

        logger.LogInformation("Discount updated for {ProductName}: {Amount}", coupon.ProductName, coupon.Amount);
        return coupon.Adapt<CouponModel>();
    }

    public override async Task<DeleteDiscountResponse> DeleteDiscount(DeleteDiscountRequest request, ServerCallContext context)
    {
        var coupon = await dbContext.Coupons
            .FirstOrDefaultAsync(c => c.ProductName == request.ProductName, context.CancellationToken)
            ?? throw new RpcException(new Status(StatusCode.NotFound,
                $"No discount found for '{request.ProductName}'."));

        dbContext.Coupons.Remove(coupon);
        await dbContext.SaveChangesAsync(context.CancellationToken);

        logger.LogInformation("Discount deleted for {ProductName}", request.ProductName);
        return new DeleteDiscountResponse { Success = true };
    }

    private static Coupon ValidCoupon(CouponModel? model)
    {
        if (model is null || string.IsNullOrWhiteSpace(model.ProductName))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Coupon with a product name is required."));
        if (model.Amount < 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Amount must not be negative."));

        return model.Adapt<Coupon>();
    }
}
