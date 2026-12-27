# API reference

## Base URLs

| Service     | Docker Compose                                   | `dotnet run` (local)                          |
|-------------|--------------------------------------------------|-----------------------------------------------|
| Catalog API | `http://localhost:6000`, `https://localhost:6060` | `http://localhost:5000`, `https://localhost:5050` |
| Basket API  | not containerized yet                            | `http://localhost:5001`, `https://localhost:5051` |

The examples below use shell variables so you can switch environments easily:

```bash
CATALOG=http://localhost:6000
BASKET=http://localhost:5001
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
