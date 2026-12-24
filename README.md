# Dawra

A Cairo delivery marketplace built with **C# · ASP.NET Core 10 · SQL Server**. The demo has 16 open restaurants and a pharmacy in four areas of Cairo, with real food photos. Customers can combine restaurant and pharmacy items in one checkout. Each store accepts its own portion, and riders deliver the portions independently. The whole interface works in English and Arabic (right to left), in light and dark themes, and runs anywhere with `docker compose up`.

[Run locally](#run-locally) · [Try an order](#try-an-order) · [Architecture](#architecture) · [Database design](#database-design) · [Tests](#tests)

![Dawra homepage with the courier artwork, round dish photos and restaurants from every area](docs/screenshots/homepage.jpg)

## What each role can do

| Role | Features |
| --- | --- |
| Customer | Tap a kind of food or search for a dish in English or Arabic, then filter by area, opening hours or offers. Add items in one tap from a store menu, see the cart count in the menu bar, save favorites and addresses, change quantities in the cart, apply vouchers, follow each part of an order live, reorder and review purchases. |
| Partner | Orders move through four stops (New, Preparing, Rider coming and On the way) with timers and late-order warnings. Accept a new order, or reject it with a reason the customer can read. The menu shows every dish as a plate with its stock and an on/off switch. Add photos, Arabic names, discounts and opening hours, and follow sales by day, best sellers and reviews. |
| Rider | A phone-first screen: one switch to go online, today's numbers and a job card per delivery with the store photo, the store-to-door route and the cash to collect. Deliveries arrive by themselves while online. Earnings are shown by day and by trip. |
| Admin | A Cairo zone health map, business approvals, vouchers, customer access, an activity log of admin actions, and reports. Zone admins have a narrower scope than super admins. |

### How orders move

1. Checkout never waits for a rider. Each store accepts its part, which then waits as *Preparing*, or rejects it with a reason: a dish is sold out, the store is too busy, or it is closing. A sold-out dish leaves the menu.
2. A rider is assigned as soon as one in the zone is free (at most three live deliveries each): when a store accepts, when a rider goes online, when a rider finishes a delivery, and every 15 seconds in the background.
3. Parts no store answers within 20 minutes are cancelled and refunded automatically. A cancelled or rejected part refunds its products and delivery minus its share of any voucher discount; when the whole order is cancelled, everything paid comes back and the voucher returns to the customer. Refunds go to the wallet; a cash order simply shows the lower amount to pay at the door.
4. Every status change is recorded in `dbo.OrderEvent`; open pages refresh live through server-sent events.

Change these in `appsettings.json`: `Orders:DispatchSeconds`, `Orders:AutoCancelMinutes` and `Orders:BackgroundWork` (not listed there by default, so the values above apply), `Database:AutoMigrate` and `Database:SeedDemoData`.

## Screenshots

Captured from the current version with the demo data.

![Browsing the restaurants of Maadi: address, search, kinds of food, then stores with photos](docs/screenshots/browse.jpg)

![A store page with its cover photo, menu sections and dish photos](docs/screenshots/store.jpg)

| Browse | Store | Cart | Tracking, Arabic | Rider |
| --- | --- | --- | --- | --- |
| ![Phone: browse](docs/screenshots/phone-browse.jpg) | ![Phone: store menu with the cart bar](docs/screenshots/phone-store.jpg) | ![Phone: cart with the price summary](docs/screenshots/phone-cart.jpg) | ![Phone: order steps in Arabic, right to left](docs/screenshots/phone-tracking.jpg) | ![Phone: rider job card with the store-to-door route](docs/screenshots/rider.jpg) |

| Partner orders | Partner menu | Partner reports |
| --- | --- | --- |
| ![Nile Kitchen with a new order to accept or reject and the four stops of an order](docs/screenshots/partner.jpg) | ![The partner's menu with dish photos, stock and on/off switches](docs/screenshots/partner-menu.jpg) | ![Sales by day, best sellers and customer reviews](docs/screenshots/partner-reports.jpg) |

| Arabic, dark theme | Admin, dark theme |
| --- | --- |
| ![The store list in Arabic, right to left, in the dark theme](docs/screenshots/arabic-dark.jpg) | ![Admin operations page with the Cairo zone health map](docs/screenshots/admin.jpg) |

## Run locally

### With Docker (Mac, Windows or Linux)

Install [Docker Desktop](https://www.docker.com/products/docker-desktop/), then from the repository root:

```bash
cp .env.example .env    # then choose your own SQL Server password in .env
docker compose up --build
```

Open [Dawra](http://127.0.0.1:5089/). The first start creates the `DawraDemo` database, installs the schema and the demo data, and applies every migration in [database/migrations](database/migrations). With demo data on, it also adds the restaurants in [database/demo](database/demo). Later starts keep your data and only apply new scripts. Stop with `docker compose stop`; `docker compose down -v` also deletes the database.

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

The seed provides 40 fictional accounts, 20 businesses (four open restaurants in each area, a pharmacy, and three that are pending, suspended or rejected), 148 products priced in EGP and eight orders. The 12 newer restaurants each have a partner with the same password, such as `partner_shamcorner_demo` or `partner_pattynine_demo`; the user directory lists them all. Order dates are relative to setup time.

## Try an order

1. Sign in as the customer and open **Cart**. Remove Panadol Extra so only Nile Kitchen remains. Choose **Cash**, review the total and place the order. Note its number.
2. Log out and sign in as the partner. Accept that number under **New** on the **Orders** page. Dawra assigns an available rider in the delivery zone.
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
    Worker["Order worker"] --> DB
    Web --> Live["/live events"]
    Live --> DB
    Auth --> DB
    DB --> SQL[("SQL Server")]
```

| Code | Responsibility |
| --- | --- |
| [Program.cs](Program.cs) and [Accounts](Features/Accounts) | Dependency injection, cookie authentication, ASP.NET Core Identity password hashing, session revalidation, antiforgery and request limits |
| [Customer](Features/Customer) | Storefront, signed checkout quotes, order history and feedback |
| [Operations](Features/Operations) | Workspaces, business management, admin controls and reports |
| [Platform](Features/Platform) | Background dispatch and auto-cancel, live page updates, `/health`, password change, the read-only `/api/v1` and language and theme switches |
| [Presentation](Presentation) and [wwwroot](wwwroot) | Shared page components, messages, the Arabic translator ([Localizer.cs](Presentation/Localizer.cs) with [ar.tsv](Localization/ar.tsv)), one [stylesheet](wwwroot/dawra.css) for every page, self-hosted fonts and the [photos](docs/PHOTO_CREDITS.md) |
| [Database.cs](Infrastructure/Database.cs) | Connection lifetime, typed parameters, serializable transactions, deadlock retry for reads and writes, and the admin audit log, which leaves out passwords and contact details |
| [DatabaseSetup.cs](Infrastructure/DatabaseSetup.cs) | Creates, seeds and upgrades the database at startup: baseline, numbered [migrations](database/migrations), then [objects.sql](database/objects.sql), and the [demo restaurants](database/demo) when demo data is on |

## Database design

The [SQL schema](database/schema.sql) has 25 tables, and the [migrations](database/migrations) add four more for order events, the admin log, partner photos and an app secret. This diagram focuses on the order path. Role tables extend Users, and each store belongs to a delivery zone.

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

- **Checkout integrity.** The server protects a quote for ten minutes. SQL rechecks the customer, address, items and total inside the checkout transaction. A unique cart reference prevents a second order from the same cart. Checkouts in one delivery area take turns, so when 50 people buy the last 10 portions at the same moment, 10 get them and 40 see that the stock changed.
- **Inventory.** Checkout deducts stock. A cancellation trigger restores units for the affected store. Partner stock edits check the previously displayed quantity and leave room for returns from pending orders. Suspending a store pauses its products. After reinstatement, the partner must reactivate the items they want to list.
- **Delivery.** Each order has at most one suborder per store. Each suborder has at most one delivery and one customer review. New riders start offline, and a rider holds at most three live deliveries.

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

[GitHub Actions](.github/workflows/build.yml) runs the same steps on Linux against SQL Server 2022 and builds the Docker image. [docs/BUG_CHECK.md](docs/BUG_CHECK.md) lists the bugs found in the two full checks, how each was fixed, and what is still open.

## Demo boundaries

Keep the demo on loopback and use fictional information. Card and wallet payments are simulated. The public accounts have individually salted hashes but share a known password. Schema changes ship as numbered migrations, applied automatically at startup. The restaurants are invented. Each store and dish keeps its photo and Arabic name in the database; most photos are from Unsplash, and [docs/PHOTO_CREDITS.md](docs/PHOTO_CREDITS.md) lists every one. A product shows a plain plate until its partner adds a photo. Uploaded photos are made small in the browser, lose their camera and location details, and are kept in the database. The screenshots were taken with WebKit, the engine of Safari.
