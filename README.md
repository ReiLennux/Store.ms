# 🛍️ Store.ms — Tienda de microservicios con .NET 9

<div align="center">

[![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core-Web_API-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://learn.microsoft.com/aspnet/core)
[![SQL Server](https://img.shields.io/badge/SQL_Server-EF_Core-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![Ocelot](https://img.shields.io/badge/Ocelot-Gateway-512BD4?style=for-the-badge)](https://github.com/ThreeMammals/Ocelot)
[![Kafka](https://img.shields.io/badge/Apache_Kafka-Eventos-231F20?style=for-the-badge&logo=apachekafka&logoColor=white)](https://kafka.apache.org)
[![Stripe](https://img.shields.io/badge/Stripe-Pagos-635BFF?style=for-the-badge&logo=stripe&logoColor=white)](https://stripe.com)

**Ejemplo de tienda en línea con autenticación, catálogo, cupones, carrito, pedidos, pagos, mensajería y gateway.**

</div>

---

## 📖 Descripción

Store.ms organiza una tienda en microservicios ASP.NET Core sobre .NET 9. Auth gestiona usuarios y roles con Identity y JWT; Products y Coupon mantienen el catálogo y los cupones; ShoppingCart y Order coordinan el carrito y los pedidos, se comunican con Product y Coupon por HTTP y publican eventos en Kafka; Order integra Stripe para pagos. Un gateway Ocelot expone un único punto de entrada y KnowCloud ofrece una interfaz MVC con carga de imágenes en Azure Blob Storage.

---

## ✨ Características destacadas

- **Autenticación y roles**: ASP.NET Core Identity, JWT Bearer y endpoint de asignación de roles.
- **Catálogo de productos**: alta, edición, borrado, consulta paginada y carga de imágenes.
- **Cupones**: CRUD y búsqueda por código.
- **Carrito**: operaciones por usuario, aplicación y retiro de cupones y notificación por Kafka.
- **Pedidos y pagos**: creación de pedidos, sesiones de Stripe, validación de pagos y cambio de estado.
- **Gateway Ocelot**: rutas centralizadas y autenticación Bearer en operaciones protegidas.
- **Mensajería Kafka**: `Confluent.Kafka` en ShoppingCart y Order con tópico configurable.
- **Interfaz MVC**: KnowCloud consume los microservicios vía `ServiceUrls` y administra blobs en Azure.
- **Swagger** en los servicios API y migraciones de EF Core versionadas.

---

## 🏗️ Arquitectura

```mermaid
flowchart TB
    Client["Cliente / Web"] --> Gateway["Gateway Ocelot<br/>:5006"]
    Gateway --> Auth["Auth.API<br/>:5001"]
    Gateway --> Coupon["Coupon.API<br/>:5002"]
    Gateway --> Products["Products.API<br/>:5003"]
    Gateway --> Cart["ShoppingCart.API<br/>:5004"]
    Gateway --> Order["Order.API<br/>:5005"]
    Cart -->|HTTP| Products
    Cart -->|HTTP| Coupon
    Cart --> Kafka[("Kafka<br/>localhost:9092")]
    Order -->|HTTP| Products
    Order -->|HTTP| Coupon
    Order --> Kafka
    Order --> Stripe["Stripe"]
    KnowCloud["KnowCloud MVC<br/>:5079"] --> Auth
    KnowCloud --> Coupon
    KnowCloud --> Products
    KnowCloud --> Cart
    KnowCloud --> Order
    KnowCloud --> Blob[("Azure Blob Storage")]
    Auth --> SQL[("SQL Server")]
    Coupon --> SQL
    Products --> SQL
    Cart --> SQL
    Order --> SQL
```

### Servicios

| Proyecto | Carpeta | Puerto | Responsabilidad |
| --- | --- | --- | --- |
| Auth.API | `API/` | `5001` | Registro, login y asignación de roles con Identity + JWT |
| Coupon.API | `Cupon.API/` | `5002` | CRUD de cupones y búsqueda por código |
| Products.API | `Products.API/` | `5003` | Catálogo, paginación e imágenes de productos |
| ShoppingCart.API | `ShoppingCart.API/` | `5004` | Carrito por usuario, cupones y eventos Kafka |
| Order.API | `Order.API/` | `5005` | Pedidos, Stripe, estado y eventos Kafka |
| Gateway | `Gateway/` | `5006` | Enrutamiento Ocelot y validación JWT |
| KnowCloud | `KnowCloud/` | `5079` (perfil de lanzamiento) | Interfaz MVC, consumo de servicios y Azure Blob |
| Web | `Web/` | `5085` (perfil de lanzamiento) | Cliente MVC alternativo; no está en la solución |

Los microservicios que fijan el puerto lo hacen con Kestrel en `Program.cs` (`ListenLocalhost` o `ListenAnyIP`). Algunos perfiles de `launchSettings.json` muestran puertos distintos; si ejecutas desde el IDE, revisa que el puerto efectivo coincida con `ocelot.json` y con `ServiceUrls`.

> [!NOTE]
> `ocelot.json`, `KnowCloud/appsettings.json` y los `ServiceUrl` de Order/ShoppingCart apuntan a `5001`–`5005`. Ejecutar los proyectos con sus perfiles de lanzamiento por defecto puede desalinear los puertos; usa Kestrel o `--urls` para mantenerlos.

---

## 🔌 Endpoints

### Auth.API — `http://localhost:5001`

| Método | Ruta | Descripción |
| --- | --- | --- |
| `POST` | `/api/AuthApi/register` | Registra un usuario |
| `POST` | `/api/AuthApi/login` | Inicia sesión y devuelve JWT |
| `POST` | `/api/AuthApi/assignRole` | Asigna un rol (requiere Bearer vía gateway) |

### Coupon.API — `http://localhost:5002`

| Método | Ruta | Descripción |
| --- | --- | --- |
| `GET` | `/api/Coupon` | Lista cupones |
| `GET` | `/api/Coupon/{id}` | Obtiene un cupón |
| `GET` | `/api/Coupon/GetByCode/{code}` | Busca por código |
| `POST` | `/api/Coupon` | Crea un cupón |
| `PUT` | `/api/Coupon` | Actualiza un cupón |
| `DELETE` | `/api/Coupon` | Elimina un cupón |

### Products.API — `http://localhost:5003`

| Método | Ruta | Descripción |
| --- | --- | --- |
| `GET` | `/api/Product` | Lista productos |
| `GET` | `/api/Product/All` | Listado paginado |
| `GET` | `/api/Product/{id}` | Obtiene un producto |
| `POST` | `/api/Product` | Crea un producto |
| `PUT` | `/api/Product` | Actualiza un producto |
| `DELETE` | `/api/Product/{id}` | Elimina un producto |

### ShoppingCart.API — `http://localhost:5004`

| Método | Ruta | Descripción |
| --- | --- | --- |
| `GET` | `/api/ShoppingCart/GetCart/{userId}` | Carrito del usuario |
| `POST` | `/api/ShoppingCart/UpsertCart` | Crea o actualiza el carrito |
| `POST` | `/api/ShoppingCart/RemoveCart` | Quita un ítem |
| `POST` | `/api/ShoppingCart/ApplyCoupon` | Aplica un cupón |
| `POST` | `/api/ShoppingCart/RemoveCoupon` | Retira el cupón |
| `POST` | `/api/ShoppingCart/EmailCartRequest` | Publica solicitud de carrito en Kafka |

### Order.API — `http://localhost:5005`

| Método | Ruta | Descripción |
| --- | --- | --- |
| `GET` | `/api/OrderAPI/GetOrders` | Lista pedidos |
| `GET` | `/api/OrderAPI/GetOrders/{id}` | Obtiene un pedido |
| `POST` | `/api/OrderAPI/CreateOrder` | Crea un pedido |
| `POST` | `/api/OrderAPI/CreateStripeSession` | Crea sesión de Stripe |
| `POST` | `/api/OrderAPI/ValidateStripeSession` | Valida el pago |
| `POST` | `/api/OrderAPI/UpdateOrderStatus/{orderId}` | Actualiza el estado |

### Gateway — `http://localhost:5006`

`Gateway/ocelot.json` define las rutas de entrada. Algunas rutas upstream no coinciden literalmente con el controlador:

| Upstream | Downstream | Observación |
| --- | --- | --- |
| `/api/AuthApi/*` | `:5001/api/AuthApi/*` | Registro y login públicos; `assignRole` con Bearer |
| `/api/Product*` | `:5003/api/Product*` | `POST`, `PUT`, `DELETE` y `GET /{id}` con Bearer |
| `/api/Coupon*` | `:5002/api/Coupon*` | Todas con Bearer |
| `/api/CartApi/GetCart/{userId}` | `:5004/api/ShoppingCart/GetCart/{userId}` | Bearer |
| `/api/CartApi/CartUpsert` | `:5004/api/ShoppingCart/UpsertCart` | Bearer |
| `/api/CartApi/RemoveCart` | `:5004/api/ShoppingCart/RemoveCart` | Bearer |
| `/api/CartApi/ApplyCoupon` | `:5004/api/ShoppingCart/ApplyCoupon` | Bearer |
| `/api/CartApi/RemoveCoupon` | `:5004/api/ShoppingCart/RemoveCoupon` | Bearer |
| `/api/OrderAPI/GetOrder/{id}` | `:5005/api/OrderAPI/GetOrders/{id}` | Bearer |
| `/api/OrderAPI/CreateStripSession` | `:5005/api/OrderAPI/CreateStripeSession` | Bearer |
| `/api/OrderAPI/ValidateStripSession` | `:5005/api/OrderAPI/ValidateStripeSession` | Bearer |
| `/api/OrderAPI/*` restantes | `:5005/api/OrderAPI/*` | Bearer |

---

## 🛠️ Tecnologías principales

- .NET 9, ASP.NET Core y Entity Framework Core 9.
- SQL Server.
- ASP.NET Core Identity, JWT Bearer e IdentityModel.
- AutoMapper 14.
- Ocelot 24.
- Confluent.Kafka 2.11.
- Stripe.net 48.
- Azure.Storage.Blobs 12 y NLog.
- Swagger / OpenAPI.
- GitHub Actions.

---

## ⚙️ Configuración y ejecución local

### 1. Requisitos previos

- .NET 9 SDK.
- SQL Server accesible.
- Kafka accesible en `localhost:9092` para los flujos de carrito y pedidos.
- Cuenta de Azure Storage si vas a usar imágenes.
- Claves de Stripe si vas a probar el checkout.

### 2. Configurar `appsettings.json`

Revisa cada proyecto y ajusta:

| Clave | Servicios | Uso |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | Auth, Coupon, Products, ShoppingCart, Order | Conexión a SQL Server |
| `ApiSettings:JwtOptions:Secret`, `Issuer`, `Audience` | Auth, Coupon, Products, ShoppingCart, Order, Gateway | Deben coincidir en todos |
| `ServiceUrl:ProductURL`, `ServiceUrl:CouponURL` | ShoppingCart, Order | URL de Products y Coupon |
| `Kafka:BootstrapServers`, `Kafka:Topic` | ShoppingCart, Order | Conexión y tópico de Kafka |
| `Stripe:SecretKey`, `Stripe:EnlaceOnPage` | Order | Claves y URL de retorno de Stripe |
| `ServiceUrls:*` | KnowCloud | URL de cada microservicio |
| `ConnectionStrings:AzureStorage` | KnowCloud | Cadena de Azure Blob Storage |

> [!WARNING]
> Los `appsettings.json` del repositorio incluyen credenciales y secretos de ejemplo. No los reutilices en producción: cámbialos y muévelos a variables de entorno, User Secrets o un gestor de secretos.

### 3. Restaurar y compilar

```bash
dotnet restore Store.ms.sln
dotnet build Store.ms.sln
```

### 4. Aplicar migraciones

Varios proyectos incluyen la carpeta `Migrations`. Aplica las migraciones con EF Core:

```bash
dotnet ef database update --project API/Auth.API.csproj
dotnet ef database update --project Cupon.API/Coupon.API.csproj
dotnet ef database update --project Products.API/Products.API.csproj
dotnet ef database update --project ShoppingCart.API/ShoppingCart.API.csproj
dotnet ef database update --project Order.API/Order.API.csproj
```

Si un proyecto no tiene migraciones, genera la base de datos con `dotnet ef migrations add` o según su configuración.

### 5. Ejecutar los servicios

Con SQL Server y Kafka activos, ejecuta cada servicio en una terminal:

```bash
dotnet run --project API/Auth.API.csproj
dotnet run --project Cupon.API/Coupon.API.csproj
dotnet run --project Products.API/Products.API.csproj
dotnet run --project ShoppingCart.API/ShoppingCart.API.csproj
dotnet run --project Order.API/Order.API.csproj
dotnet run --project Gateway/Gateway.csproj
```

Para KnowCloud y Web:

```bash
dotnet run --project KnowCloud/KnowCloud.csproj
dotnet run --project Web/Web.csproj
```

Los archivos `.http` de cada proyecto (`API/API.http`, `Products.API/Products.API.http`, `Order.API/Order.API.http`, `ShoppingCart.API/ShoppingCart.API.http`, `Cupon.API/Cupon.API.http`, `Gateway/Gateway.http`) sirven como ejemplos de peticiones.

---

## 🚀 CI/CD

El workflow [`.github/workflows/compilar_y_desplegar.yml`](.github/workflows/compilar_y_desplegar.yml) se ejecuta en:

- `push` a `master` con cambios en `Products.API/**` o en el propio workflow.
- `workflow_dispatch`.

Pasos: checkout, setup de .NET `9.0.X`, `dotnet --info`, caché NuGet, restore, build Release, `dotnet test` y `dotnet publish` de `Products.API`. No despliega a un entorno ni compila el resto de los proyectos.

---

## 📂 Estructura del proyecto

```text
Store.ms/
├── Store.ms.sln
├── API/                    # Auth.API
├── Cupon.API/              # Coupon.API
├── Products.API/           # Products.API
├── ShoppingCart.API/       # ShoppingCart.API
├── Order.API/              # Order.API
├── Gateway/                # Ocelot + JWT
├── KnowCloud/              # MVC + Azure Blob
├── Web/                    # MVC alternativo (fuera de la solución)
├── LICENSE.txt             # MIT
└── .github/workflows/      # CI de Products.API
```

---

## 📄 Licencia

MIT. Consulta [`LICENSE.txt`](LICENSE.txt).
