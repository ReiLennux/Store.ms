# Store.ms

Ejemplo de tienda en línea construida como microservicios con .NET 9. Incluye autenticación con ASP.NET Core Identity y JWT, catálogo de productos, cupones, carrito de compras, pedidos con Stripe y Kafka, un gateway Ocelot, una interfaz MVC y un servicio de integración con Azure Blob Storage.

## Arquitectura

```text
Cliente / Web
     │
     ▼
Gateway (Ocelot, :5006)
     ├── Auth.API (:5001)
     ├── Coupon.API (:5002)
     ├── Products.API (:5003)
     ├── ShoppingCart.API (:5004) ──► Products.API, Coupon.API, Kafka
     └── Order.API (:5005) ────────► Products.API, Coupon.API, Kafka, Stripe

KnowCloud ──► Auth.API, Coupon.API, Products.API, ShoppingCart.API, Order.API, Azure Blob
```

Los microservicios de API y el gateway comparten JWT con los mismos valores de `ApiSettings:JwtOptions` y usan SQL Server como base de datos (`ConnectionStrings:DefaultConnection`).

## Servicios

### Auth.API (`API/`)

- Proyecto: `Auth.API.csproj`.
- Puerto: `5001`.
- Responsabilidad: registro, inicio de sesión y asignación de roles con Identity y JWT.
- Endpoints: `POST /api/AuthApi/register`, `POST /api/AuthApi/login`, `POST /api/AuthApi/assignRole`.
- Incluye migraciones de EF Core en `API/Migrations`.

### Coupon.API (`Cupon.API/`)

- Proyecto: `Coupon.API.csproj`.
- Puerto: `5002`.
- Responsabilidad: CRUD de cupones y consulta por código.
- Endpoints: `GET /api/Coupon`, `GET /api/Coupon/{id}`, `GET /api/Coupon/GetByCode/{code}`, `POST /api/Coupon`, `PUT /api/Coupon`, `DELETE /api/Coupon`.

### Products.API (`Products.API/`)

- Proyecto: `Products.API.csproj`.
- Puerto: `5003`.
- Responsabilidad: catálogo de productos, paginación y gestión de imágenes.
- Endpoints: `GET /api/Product`, `GET /api/Product/All`, `GET /api/Product/{id}`, `POST /api/Product`, `PUT /api/Product`, `DELETE /api/Product/{id}`.
- Es el único proyecto incluido en el workflow de CI/CD actual.

### ShoppingCart.API (`ShoppingCart.API/`)

- Proyecto: `ShoppingCart.API.csproj`.
- Puerto: `5004`.
- Responsabilidad: carrito por usuario, aplicación y retiro de cupones, y envío de eventos a Kafka.
- Endpoints: `GET /api/ShoppingCart/GetCart/{userId}`, `POST /api/ShoppingCart/UpsertCart`, `POST /api/ShoppingCart/RemoveCart`, `POST /api/ShoppingCart/ApplyCoupon`, `POST /api/ShoppingCart/RemoveCoupon`, `POST /api/ShoppingCart/EmailCartRequest`.

### Order.API (`Order.API/`)

- Proyecto: `Order.API.csproj`.
- Puerto: `5005` según el gateway.
- Responsabilidad: creación y consulta de pedidos, sesiones de Stripe, validación de pagos, actualización de estado y publicación en Kafka.
- Endpoints: `GET /api/OrderAPI/GetOrders`, `GET /api/OrderAPI/GetOrders/{id}`, `POST /api/OrderAPI/CreateOrder`, `POST /api/OrderAPI/CreateStripeSession`, `POST /api/OrderAPI/ValidateStripeSession`, `POST /api/OrderAPI/UpdateOrderStatus/{orderId}`.

### Gateway (`Gateway/`)

- Proyecto: `Gateway.csproj`.
- Puerto: `5006`.
- Responsabilidad: enrutamiento con Ocelot, autenticación JWT y punto único de entrada.
- Configuración: `Gateway/ocelot.json`. Incluye rutas para Auth, Product, Coupon, ShoppingCart y Order; algunas rutas protegen operaciones con `AuthenticationProviderKey: Bearer`.
- Algunas plantillas upstream no coinciden literalmente con los nombres de los controladores (`CartApi`, `CreateStripSession`, `ValidateStripSession`); usa esas rutas del gateway tal como están definidas en `ocelot.json`.

### KnowCloud (`KnowCloud/`)

- Proyecto: `KnowCloud.csproj`.
- Responsabilidad: interfaz MVC que consume los microservicios mediante `ServiceUrls` y administra imágenes en Azure Blob Storage (`ConnectionStrings:AzureStorage`).
- No tiene puerto fijo configurado en `Program.cs`; usa el perfil de lanzamiento de ASP.NET Core.

### Web (`Web/`)

- Proyecto: `Web.csproj`.
- Responsabilidad: cliente MVC alternativo con controladores de autenticación, productos, usuarios y home.
- No está incluido en `Store.ms.sln`.

## Tecnologías

- .NET 9, ASP.NET Core y Entity Framework Core.
- SQL Server.
- ASP.NET Core Identity y JWT Bearer.
- AutoMapper.
- Ocelot 24.
- Confluent.Kafka 2.11.
- Stripe.net.
- Azure.Storage.Blobs y NLog.
- GitHub Actions.

## Requisitos

- .NET 9 SDK.
- SQL Server accesible (la configuración de ejemplo apunta a `localhost,1433`).
- Kafka accesible en `localhost:9092` para los flujos de carrito y pedidos.
- Una cuenta de Azure Storage si vas a usar la carga de imágenes.
- Credenciales de Stripe si vas a probar el checkout.

## Configuración

Cada servicio tiene su propio `appsettings.json`. Revisa y ajusta, como mínimo:

- `ConnectionStrings:DefaultConnection`: conexión a SQL Server.
- `ApiSettings:JwtOptions:Secret`, `Issuer` y `Audience`: deben ser iguales en todos los servicios y en el gateway.
- `ServiceUrl:ProductURL` en `Order.API`; `ServiceUrl:ProductUrl` y `ServiceUrl:CouponUrl` en `ShoppingCart.API`.
- `Kafka:BootstrapServers` y `Kafka:Topic` en `Order.API` y `ShoppingCart.API`.
- `Stripe:SecretKey` y `Stripe:EnlaceOnPage` en `Order.API`.
- `ServiceUrls:*` y `ConnectionStrings:AzureStorage` en `KnowCloud`.

Los archivos `appsettings.json` del repositorio contienen credenciales de ejemplo. No las reutilices en producción: cámbialas y muévelas a variables de entorno, User Secrets o un gestor de secretos.

## Ejecución local

Instala dependencias y compila la solución:

```bash
dotnet restore Store.ms.sln
dotnet build Store.ms.sln
```

Ejecuta los servicios en terminales separadas (con SQL Server y Kafka activos):

```bash
dotnet run --project API/Auth.API.csproj
dotnet run --project Cupon.API/Coupon.API.csproj
dotnet run --project Products.API/Products.API.csproj
dotnet run --project ShoppingCart.API/ShoppingCart.API.csproj
dotnet run --project Order.API/Order.API.csproj
dotnet run --project Gateway/Gateway.csproj
```

Para la interfaz MVC:

```bash
dotnet run --project KnowCloud/KnowCloud.csproj
# Opcional:
dotnet run --project Web/Web.csproj
```

Aplica las migraciones de EF Core antes de probar los endpoints. Varios proyectos incluyen carpeta `Migrations` y el paquete `Microsoft.EntityFrameworkCore.Design`; otros pueden requerir generar la base de datos con `dotnet ef database update --project <proyecto>`.

Los archivos `.http` de cada proyecto (`API/API.http`, `Products.API/Products.API.http`, `Order.API/Order.API.http`, `ShoppingCart.API/ShoppingCart.API.http`, `Cupon.API/Cupon.API.http`, `Gateway/Gateway.http`) contienen ejemplos de peticiones.

## CI/CD

`.github/workflows/compilar_y_desplegar.yml` se ejecuta en `push` a `master` cuando cambian `Products.API/**` o el propio workflow, y también mediante `workflow_dispatch`. Configura .NET 9, restaura, compila, ejecuta pruebas y publica `Products.API`. No despliega automáticamente a un entorno.

## Estructura

```text
Store.ms/
├── API/               # Auth.API (Identity + JWT)
├── Cupon.API/         # Cupones
├── Products.API/      # Productos
├── ShoppingCart.API/  # Carrito + Kafka
├── Order.API/         # Pedidos + Stripe + Kafka
├── Gateway/           # Ocelot
├── KnowCloud/         # MVC + Azure Blob
├── Web/               # MVC alternativo
└── .github/workflows/ # CI de Products.API
```

## Licencia

MIT. Consulta `LICENSE.txt`.
