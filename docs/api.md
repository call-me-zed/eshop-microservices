# API reference

## Base URLs

Clients should call the services through the **API gateway**, which strips the service prefix and forwards the rest of the path:

| Gateway path                | Forwards to   |
|-----------------------------|---------------|
| `/catalog-service/{**path}` | Catalog API `/{path}` |
| `/basket-service/{**path}`  | Basket API `/{path}`  |

So `GET /catalog-service/products` on the gateway is `GET /products` on Catalog.

| Service       | Docker Compose                                    | `dotnet run` (local)                              |
|---------------|---------------------------------------------------|---------------------------------------------------|
| API gateway   | `http://localhost:6004`, `https://localhost:6064` | `http://localhost:5004`, `https://localhost:5054` |
| Catalog API   | `http://localhost:6000`, `https://localhost:6060` | `http://localhost:5000`, `https://localhost:5050` |
| Basket API    | `http://localhost:6001`, `https://localhost:6061` | `http://localhost:5001`, `https://localhost:5051` |
| Discount gRPC | `localhost:6002` (h2c), `localhost:6062` (TLS)    | `localhost:5002` (h2c), `localhost:5052` (TLS)    |

The examples below use shell variables so you can switch environments easily:

```bash
GATEWAY=http://localhost:6004
CATALOG=$GATEWAY/catalog-service   # or http://localhost:6000 to bypass the gateway
BASKET=$GATEWAY/basket-service     # or http://localhost:6001
```

## Error format

Unhandled errors are returned as RFC 7807 `ProblemDetails` by `CustomExceptionHandler`:

```json
{
  "title": "ValidationException",
  "status": 400,
  "detail": "Validation failed: ...",
  "instance": "/products",
  "traceId": "0HN...:00000001",
  "errors": [ { "propertyName": "Name", "errorMessage": "Product name is required." } ]
}
```

| Exception             | Status |
|-----------------------|--------|
| `ValidationException` | 400 (includes `errors`) |
| `BadRequestException` | 400    |
| `NotFoundException` (e.g. `ProductNotFoundException`, `BasketNotFoundException`) | 404 |
| anything else         | 500    |

---

## Catalog API

### Product model

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "IPhone X",
  "categories": ["Smart Phone"],
  "description": "Flagship smartphone",
  "imageFile": "product-1.png",
  "price": 950.00
}
```

### Health check

`GET /health`

```bash
curl $CATALOG/health
```

Response `200 OK` (`503` when the database is unreachable):

```json
{ "status": "Healthy", "totalDuration": "00:00:00.01", "entries": { "npgsql": { "status": "Healthy", ... } } }
```

### Create product

`POST /products`

| Field         | Type       | Rules             |
|---------------|------------|-------------------|
| `name`        | string     | required          |
| `categories`  | string[]   | at least one item |
| `description` | string     |                   |
| `imageFile`   | string     | required          |
| `price`       | decimal    | must be > 0       |

```bash
curl -X POST $CATALOG/products \
  -H "Content-Type: application/json" \
  -d '{
    "name": "Pixel 9",
    "categories": ["Smart Phone"],
    "description": "Google flagship phone",
    "imageFile": "product-3.png",
    "price": 799.00
  }'
```

Response `201 Created`, `Location: /products/{id}`:

```json
{ "id": "0193f2a1-6c1e-7d4b-9a0e-2f1b3c4d5e6f" }
```

Errors: `400` when validation fails.

### Get products (paged)

`GET /products?pageNumber={n}&pageSize={n}` — both optional, default `pageNumber=1`, `pageSize=10`.

```bash
curl "$CATALOG/products"
curl "$CATALOG/products?pageNumber=2&pageSize=5"
```

Response `200 OK`:

```json
{
  "products": [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "IPhone X",
      "categories": ["Smart Phone"],
      "description": "This phone is the company's biggest change ...",
      "imageFile": "product-1.png",
      "price": 950.00
    }
  ]
}
```

### Get product by id

`GET /products/{id}`

```bash
curl $CATALOG/products/3fa85f64-5717-4562-b3fc-2c963f66afa6
```

Response `200 OK`:

```json
{
  "product": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "name": "IPhone X",
    "categories": ["Smart Phone"],
    "description": "This phone is the company's biggest change ...",
    "imageFile": "product-1.png",
    "price": 950.00
  }
}
```

Errors: `404` (`ProductNotFoundException`) when the id does not exist.

### Update product

`PUT /products/{id}` — body has the same fields as create; all fields are overwritten.

```bash
curl -X PUT $CATALOG/products/3fa85f64-5717-4562-b3fc-2c963f66afa6 \
  -H "Content-Type: application/json" \
  -d '{
    "name": "IPhone X (Refurbished)",
    "categories": ["Smart Phone", "Refurbished"],
    "description": "Refurbished flagship phone",
    "imageFile": "product-1.png",
    "price": 650.00
  }'
```

Response `200 OK`:

```json
{ "isSuccess": true }
```

Errors: `404` (`ProductNotFoundException`) when the id does not exist.

### Delete product

`DELETE /products/{id}`

```bash
curl -X DELETE $CATALOG/products/3fa85f64-5717-4562-b3fc-2c963f66afa6
```

Response `200 OK`:

```json
{ "isSuccess": true }
```

Errors: `404` (empty body) when the id does not exist.

---

## Basket API

A basket (shopping cart) is identified by `username`.

### ShoppingCart model

```json
{
  "username": "swn",
  "items": [
    {
      "quantity": 2,
      "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "color": "Black",
      "price": 950.00,
      "productName": "IPhone X"
    }
  ],
  "totalPrice": 1900.00
}
```

`totalPrice` is computed (`sum(price * quantity)`) and is ignored if sent in a request.

### Store basket (create or replace)

`POST /basket`

| Field                     | Type    | Rules    |
|---------------------------|---------|----------|
| `shoppingCart.username`   | string  | required |
| `shoppingCart.items[]`    | array   |          |

Posting again for the same `username` replaces the whole basket.

Before saving, Basket calls **Discount.Grpc** (`GetDiscount`) for each item and subtracts the coupon `amount` from its `price` (never below 0). With the seed data, `IPhone X` drops by 150 and `Samsung 10` by 100. If the discount service is unreachable, the basket is still stored at full price and a warning is logged.

```bash
curl -X POST $BASKET/basket \
  -H "Content-Type: application/json" \
  -d '{
    "shoppingCart": {
      "username": "swn",
      "items": [
        {
          "quantity": 2,
          "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
          "color": "Black",
          "price": 950.00,
          "productName": "IPhone X"
        },
        {
          "quantity": 1,
          "productId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
          "color": "Blue",
          "price": 840.00,
          "productName": "Samsung 10"
        }
      ]
    }
  }'
```

Response `201 Created`, `Location: /basket/swn`:

```json
{ "username": "swn" }
```

Errors: `400` when validation fails.

### Get basket

`GET /basket/{username}`

```bash
curl $BASKET/basket/swn
```

Response `200 OK`:

```json
{
  "shoppingCart": {
    "username": "swn",
    "items": [
      { "quantity": 2, "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6", "color": "Black", "price": 950.00, "productName": "IPhone X" },
      { "quantity": 1, "productId": "7c9e6679-7425-40de-944b-e07fc1f90ae7", "color": "Blue", "price": 840.00, "productName": "Samsung 10" }
    ],
    "totalPrice": 2740.00
  }
}
```

Errors: `404` (`BasketNotFoundException`) when no basket exists for the user.

### Delete basket

`DELETE /basket/{username}`

```bash
curl -X DELETE $BASKET/basket/swn
```

Response `200 OK` (returned even if the basket did not exist):

```json
{ "isSuccess": true }
```

---

## Discount gRPC

Internal service, called by Basket. It is not routed through the gateway. The contract is in [`src/Services/Discount/Discount.Grpc/Protos/discount.proto`](../src/Services/Discount/Discount.Grpc/Protos/discount.proto); coupons are stored in SQLite and keyed by product name.

| RPC              | Request                     | Response                 | Errors |
|------------------|-----------------------------|--------------------------|--------|
| `GetDiscount`    | `{ productName }`           | `CouponModel` (`amount` 0 when no coupon exists) | — |
| `CreateDiscount` | `{ coupon: CouponModel }`   | `CouponModel`            | `ALREADY_EXISTS`, `INVALID_ARGUMENT` |
| `UpdateDiscount` | `{ coupon: CouponModel }`   | `CouponModel`            | `NOT_FOUND`, `INVALID_ARGUMENT` |
| `DeleteDiscount` | `{ productName }`           | `{ success }`            | `NOT_FOUND` |

`CouponModel` is `{ id, productName, description, amount }`.

In Development the service exposes gRPC reflection, so you can call it with [grpcurl](https://github.com/fullstorydev/grpcurl):

```bash
grpcurl -plaintext localhost:6002 list
grpcurl -plaintext -d '{"productName":"IPhone X"}' localhost:6002 discount.DiscountProtoService/GetDiscount
grpcurl -plaintext -d '{"coupon":{"productName":"Huawei Plus","description":"Huawei Discount","amount":50}}' \
  localhost:6002 discount.DiscountProtoService/CreateDiscount
```
