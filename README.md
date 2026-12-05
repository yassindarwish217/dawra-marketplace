# Dawra · Local Delivery Marketplace

Dawra connects customers to neighborhood restaurants and pharmacies. I built the web application as an individual Databases I project using ASP.NET Core, C#, SQL Server, HTML, CSS, and JavaScript.

![Dawra homepage showing the marketplace and four role options](docs/dawra-homepage.jpg)

## Workspaces

| Role | What you can do |
| --- | --- |
| Customer | Browse by business name or product category, manage addresses and favorites, review checkout costs, track order progress, and leave feedback. |
| Partner | Apply for business approval, update business details, manage the product catalog, and review sales and feedback. |
| Rider | Set availability, update pick-up and delivery status, and review delivery history, ratings, and earnings. |
| Admin | Review business applications, manage delivery zones and vouchers, and monitor orders, revenue, and rider performance. |

The app runs on ASP.NET Core with server-rendered HTML and role-based access control. It uses SQL Server stored procedures for marketplace operations such as placing orders and assigning deliveries. Reports and browse pages read from SQL Server functions and views.

## Run locally

### Windows quick start

You need the **.NET 10 SDK**, **SQL Server Express**, and the two Databases I files from the course materials.

- Milestone 3 database solution (`MS3_Database_Solution.sql`)
- Milestone 2 sample data (`seed_data.sql`)

From the repository root in Windows PowerShell, replace the two file paths with your local copies. The setup script creates a new `DawraDemo` database, installs the schema and sample data, and adds the [product categories view](database/product-categories.sql). It leaves the input files and existing databases alone.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Initialize-Dawra.ps1 -SchemaPath 'C:\path\to\MS3_Database_Solution.sql' -SeedPath 'C:\path\to\seed_data.sql'

$env:ConnectionStrings__Marketplace = 'Server=.\SQLEXPRESS;Database=DawraDemo;Integrated Security=True;TrustServerCertificate=True'
dotnet run --project Marketplace.csproj --urls http://127.0.0.1:5089
~~~

Windows authentication must be able to create a database. If your SQL Server uses a different instance, pass `-Server` and update `Server=` in the connection string. To repeat setup with a separate database, pass a new `-Database` name and update `Database=` to match.

Open [http://127.0.0.1:5089/](http://127.0.0.1:5089/) and choose a role. Use the sample credentials in your local seed file, or register a customer, partner, or rider.

### Manual setup

In a SQL Server query tool, run the course schema to create the marketplace database. Edit a local copy of the seed script so its `USE` statement points to that database, then run the seed and [database/product-categories.sql](database/product-categories.sql) against it. Set `ConnectionStrings__Marketplace` for your SQL Server instance and run the same `dotnet run` command above.

## Verification

The application builds in Release mode. During development, I verified role-specific sign-in for all four roles against a seeded SQL Server instance and checked the customer category browse page with the helper view installed.
