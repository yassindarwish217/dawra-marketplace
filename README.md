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

Use Windows, Git, the .NET 10 SDK, Windows PowerShell and a running SQL Server Express instance named `SQLEXPRESS`. Your Windows account needs permission to create a database. Run these commands in PowerShell.

```powershell
git clone https://github.com/yassindarwish217/dawra-marketplace.git
cd dawra-marketplace
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Initialize-Dawra.ps1 -Database DawraDemo
```

Wait for the installer to finish successfully. It creates a new database and installs the [schema](database/schema.sql), [seed](database/demo-data.sql) and [category view](database/product-categories.sql) in one transaction after database creation. Existing database names are refused. If setup fails after creation, an empty database may remain. Use a fresh name and update the connection string to match.

```powershell
$env:ConnectionStrings__Marketplace = 'Server=.\SQLEXPRESS;Database=DawraDemo;Integrated Security=True;TrustServerCertificate=True'
dotnet run --project Marketplace.csproj --urls http://127.0.0.1:5089
```

Open [Dawra](http://127.0.0.1:5089/) on the same computer. On later runs, use only the second block from the repository root. For another SQL instance, pass `-Server` to the installer and change `Server` in both connection strings.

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

From the repository root, build the application and run the validation tests without SQL Server.

```powershell
dotnet build Marketplace.csproj -c Release
dotnet test tests/Dawra.Tests.csproj -c Release --filter FullyQualifiedName~ValidationTests
```

For the complete [xUnit suite](tests/WorkflowTests.cs), create a **separate, disposable** database with an unused name beginning with `DawraQA_`. The tests create accounts and leave order history behind. The application database is never selected automatically.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Initialize-Dawra.ps1 -Database DawraQA_Tests
$env:DawraTestConnection = 'Server=.\SQLEXPRESS;Database=DawraQA_Tests;Integrated Security=True;TrustServerCertificate=True'
dotnet test tests/Dawra.Tests.csproj -c Release
```

The full suite includes validation, all four role logins, session invalidation, [dispatch](scripts/Test-Acceptance.sql), [inventory](scripts/Test-Inventory.sql), stale quotes and concurrent checkout retries. [GitHub Actions](.github/workflows/build.yml) builds the app and runs the suite against a fresh SQL Server LocalDB instance on Windows.

## Demo boundaries

Keep the demo on loopback and use fictional information. Card and wallet payments are simulated. The public accounts have individually salted hashes but share a known password. The installer targets new databases and includes no upgrade migration. Listing images come from a bundled set mapped by name, with a fallback illustration for new products. Mobile captures use Edge device emulation.
