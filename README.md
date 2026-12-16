# Dawra

A Cairo delivery marketplace built with **C# · ASP.NET Core 10 · SQL Server**. Customers can combine restaurant and pharmacy items in one checkout. Each store accepts its own portion, and riders deliver the portions independently.

[Run locally](#run-locally) · [Try an order](#try-an-order) · [Architecture](#architecture) · [Database design](#database-design) · [Tests](#tests)

![Dawra homepage with Cairo courier artwork and four role sign-ins](docs/screenshots/homepage.jpg)

## What each role can do

| Role | Features |
| --- | --- |
| Customer | Search and filter by area, category, availability or promotion. Save favorites and addresses, apply vouchers, track deliveries, reorder and review purchases. |
| Partner | Manage a store, adjust stock and discounts, accept orders and inspect sales by product. |
| Rider | Set availability, record pickup and delivery, and check earnings and delivery history. |
| Admin | Review businesses, issue vouchers, manage access and monitor orders. Zone admins have a narrower scope than super admins. |

## Screenshots

The following captures show the running application in Microsoft Edge with synthetic data. The delivered order and inventory reflect activity after setup.

![Customer browsing restaurants and a pharmacy in Maadi with prices and delivery estimates](docs/screenshots/browse.jpg)

| [Partner dashboard](docs/screenshots/partner.jpg) | [Rider assignments](docs/screenshots/rider.jpg) |
| --- | --- |
| ![Nile Kitchen orders and stock](docs/screenshots/partner.jpg) | ![Assigned deliveries and rider earnings](docs/screenshots/rider.jpg) |

[Admin dashboard](docs/screenshots/admin.jpg) · [Delivered order and feedback](docs/screenshots/delivery.jpg) · [Mobile order history](docs/screenshots/mobile-history.jpg)

## Run locally

### With Docker (Mac, Windows or Linux)

Install [Docker Desktop](https://www.docker.com/products/docker-desktop/), then from the repository root:

```bash
cp .env.example .env    # then choose your own SQL Server password in .env
docker compose up --build
```

Open [Dawra](http://127.0.0.1:5089/). The first start creates the `DawraDemo` database, installs the schema and the demo data, and applies every migration in [database/migrations](database/migrations). Later starts keep your data and only apply new migrations. Stop with `docker compose stop`; `docker compose down -v` also deletes the database.

### With the .NET SDK and your own SQL Server

Point the app at any SQL Server. It creates the database if it is missing:

```bash
export ConnectionStrings__Marketplace='Server=127.0.0.1,1433;Database=DawraDemo;User Id=sa;Password=<your password>;TrustServerCertificate=True'
export Database__SeedDemoData=true
dotnet run --project Marketplace.csproj --urls http://127.0.0.1:5089
```

You can also keep the connection string in user secrets (`dotnet user-secrets set ConnectionStrings:Marketplace '...'`). On Windows with SQL Server Express, `scripts/Initialize-Dawra.ps1 -Database DawraDemo` sets up the database with your Windows login.

### Demo accounts

Choose the matching role on the homepage. All four accounts use the public demo password **`DawraDemo123!`**.

| Customer | Partner | Rider | Super admin |
| --- | --- | --- | --- |
| `customer_demo` | `partner_demo` | `rider_demo` | `admin_demo` |

The seed provides 24 fictional accounts, eight businesses, 20 products priced in EGP and eight orders. Order dates are relative to setup time.

## Try an order

1. Sign in as the customer and open **Cart**. Remove Panadol Extra so only Nile Kitchen remains. Choose **Cash**, review the total and place the order. Note its number.
2. Log out and sign in as the partner. Accept that number under **Incoming orders**. Dawra assigns an available rider in the delivery zone.
3. Sign in as the rider. Find the same number, mark it picked up, then mark it delivered. The seeded assignment can change if other orders or rider availability change.
4. Return as the customer and open **Orders → Past**. View the delivered order, rate the rider or leave a review. The admin dashboard shows the remaining live queue.

## Architecture

A single ASP.NET Core application serves HTML through Minimal API endpoints. C# assembles the pages, with responsive CSS and JavaScript for form feedback. Microsoft.Data.SqlClient connects to SQL Server using parameterized commands.

```mermaid
flowchart LR
    Browser --> Web["ASP.NET Core endpoints"]
    Web --> Auth["Account and session checks"]
    Web --> UI["HTML and assets"]
    Web --> DB["Database.cs"]
    Auth --> DB
    DB --> SQL[("SQL Server")]
```

| Code | Responsibility |
| --- | --- |
| [Program.cs](Program.cs) and [Accounts](Features/Accounts) | Dependency injection, cookie authentication, ASP.NET Core Identity password hashing, session revalidation, antiforgery and request limits |
| [Customer](Features/Customer) | Storefront, signed checkout quotes, order history and feedback |
| [Operations](Features/Operations) | Workspaces, business management, admin controls and reports |
| [Presentation](Presentation) and [wwwroot](wwwroot) | Shared page components, messages, styles and local imagery |
| [Database.cs](Infrastructure/Database.cs) | Connection lifetime, typed parameters and serializable transactions for stored procedure writes |

## Database design

The [SQL schema](database/schema.sql) has 25 tables. This diagram focuses on the order path. Role tables extend Users, and each store belongs to a delivery zone.

```mermaid
erDiagram
    Customer ||--o{ Address : saves
    Customer ||--o{ Cart : owns
    Address ||--o{ Cart : serves
    Cart ||--o{ CartItem : contains
    Business ||--o{ Product : lists
    Product ||--o{ CartItem : appears_in
    Cart ||--o| Orders : becomes
    Orders ||--o| Payment : records
    Orders ||--|{ SubOrder : splits_into
    Business ||--o{ SubOrder : accepts
    SubOrder ||--o| Delivery : dispatches
    Rider ||--o{ Delivery : fulfils
    SubOrder ||--o| Feedback : receives
```

- **Checkout integrity.** The server protects a quote for ten minutes. SQL rechecks the customer, address, items and total inside the checkout transaction. A unique cart reference prevents a second order from the same cart.
- **Inventory.** Checkout deducts stock. A cancellation trigger restores units for the affected store. Partner stock edits check the previously displayed quantity and leave room for returns from pending orders. Suspending a store pauses its products. After reinstatement, the partner must reactivate the items they want to list.
- **Delivery.** Each order has at most one suborder per store. Each suborder has at most one delivery and one customer review.

## Tests

```bash
dotnet test tests/Dawra.Tests.csproj -c Release
```

Without a database the SQL tests are skipped. To run them, create a **separate, disposable** database whose name starts with `DawraQA_` (the tests add accounts and orders), then point `DawraTestConnection` at it:

```bash
export DawraTestConnection='Server=127.0.0.1,1433;Database=DawraQA_Tests;User Id=sa;Password=<your password>;TrustServerCertificate=True'
ConnectionStrings__Marketplace="$DawraTestConnection" Database__SeedDemoData=true dotnet run --project Marketplace.csproj -- --setup-only
dotnet test tests/Dawra.Tests.csproj -c Release
```

[GitHub Actions](.github/workflows/build.yml) runs the same steps on Linux against SQL Server 2022 and builds the Docker image.

## Demo boundaries

Keep the demo on loopback and use fictional information. Card and wallet payments are simulated. The public accounts have individually salted hashes but share a known password. Schema changes ship as numbered migrations, applied automatically at startup. Listing images come from a bundled set mapped by name, with a fallback illustration for new products. Mobile captures use Edge device emulation.
