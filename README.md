# Dawra

**One local order, four workspaces.** Dawra is a delivery marketplace for neighborhood restaurants and pharmacies. I built the application as an individual Databases I project using ASP.NET Core, C#, and SQL Server.

[Try it locally](#try-it-locally) · [Walk through an order](#walk-through-an-order) · [Read the code](#how-it-fits-together)

![Dawra home page with sign-in options for customers, partners, riders, and admins](docs/dawra-homepage.jpg)

## Walk through an order

![Customer storefront showing the delivery address, search filters, and nearby stores](docs/dawra-catalog.jpg)

| Workspace | What to look for |
| --- | --- |
| Customer | Combine name, category, and availability filters. Compare store ratings and delivery estimates, review checkout costs, and track active orders. |
| Partner | Manage the catalog, review orders and sales, and see customer feedback. |
| Rider | See assigned deliveries, update pickup and delivery status, and review earnings. |
| Admin | Review business applications, manage delivery zones and vouchers, and monitor marketplace activity. |

Start with **Customer → Browse**. Browse defaults to the active delivery area, with an option to compare stores across all areas. Open **Orders** to switch between active deliveries and past orders. The demo loads existing orders as well as products, so you can explore before placing a new order. Then sign in as a partner or rider to see how the same marketplace looks from another role.

## Try it locally

You need the **.NET 10 SDK**, **Windows PowerShell**, and **SQL Server Express**. Use a local Windows account that can create databases on the instance.

From a fresh clone, run these commands from the repository root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Initialize-Dawra.ps1

$env:ConnectionStrings__Marketplace = 'Server=.\SQLEXPRESS;Database=DawraDemo;Integrated Security=True;TrustServerCertificate=True'
dotnet run --project Marketplace.csproj --urls http://127.0.0.1:5089
```

Open [localhost:5089](http://127.0.0.1:5089/) and pick a role. All four sample accounts use the local demo password `DawraDemo123!`.

| Customer | Partner | Rider | Admin |
| --- | --- | --- | --- |
| `customer_demo` | `partner_demo` | `rider_demo` | `admin_demo` |

The installer creates a fresh database and applies the course-derived [schema](database/schema.sql), [synthetic sample data](database/demo-data.sql), and [category view](database/product-categories.sql). Existing databases are preserved. To use a different instance or an unused database name, pass `-Server` or `-Database` and match the connection string. To load your own Databases I files, pass `-SchemaPath` and `-SeedPath` together.

Dawra is a local coursework demo. It uses simulated payments and the course database’s password format. Use fictional data when testing it.

## How it fits together

```mermaid
flowchart LR
    Browser["Browser"] --> App["ASP.NET Core<br/>Routes, role checks, and HTML"]
    App --> SQL["SQL Server<br/>Stored procedures, views, and functions"]
```

| Start here | Follow the code |
| --- | --- |
| Startup and sign-in | [Program.cs](Program.cs), [Accounts.cs](Accounts.cs) |
| Catalog, cart, and checkout | [Shop.cs](Shop.cs), [CustomerOrders.cs](CustomerOrders.cs) |
| SQL queries and reports | [Database.cs](Database.cs), [Reports.cs](Reports.cs), [schema.sql](database/schema.sql) |

`dotnet build Marketplace.csproj -c Release` compiles the app. The demo was verified on SQL Server Express by creating a fresh database, signing in through all four workspaces, browsing the seeded catalog, and placing a cash test order.

The database schema is adapted from the Databases I Milestone 3 solution. The seed uses the course fixture layout with synthetic accounts, addresses, phone numbers, and payment records.
