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

You need the **.NET 10 SDK**, **SQL Server**, and access to the **Databases I course SQL schema and seed**. The repository includes the project-specific helper view in [database/product-categories.sql](database/product-categories.sql). Obtain the base schema and seed from the course materials.

On a fresh SQL Server instance:

1. Run the course schema script to create the marketplace database.
2. Update the seed script's database target to match the database you created and run it to load sample records.
3. Select your marketplace database in SQL Server Management Studio and run [database/product-categories.sql](database/product-categories.sql).
4. From the repository root, set the connection string and start Dawra. This example uses Windows PowerShell and local SQL Server Express with Windows authentication. Replace the database placeholder with the name created in step 1.

~~~powershell
$env:ConnectionStrings__Marketplace = 'Server=.\SQLEXPRESS;Database=<your-marketplace-database>;Integrated Security=True;TrustServerCertificate=True'
dotnet restore Marketplace.csproj
dotnet run --project Marketplace.csproj --urls http://127.0.0.1:5089
~~~

Open [http://127.0.0.1:5089/](http://127.0.0.1:5089/) and choose a role. Use the test credentials from the course materials, or register a customer, partner, or rider once the database is configured.

## Verification

The application builds in Release mode. During development, I verified role-specific sign-in for all four roles against a seeded SQL Server instance and checked the customer category browse page with the helper view installed.
