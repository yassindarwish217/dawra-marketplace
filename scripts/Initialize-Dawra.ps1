[CmdletBinding()]
param(
    [string]$Server = '.\SQLEXPRESS',

    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,79}$')]
    [string]$Database = 'DawraDemo',

    [switch]$NoDemoData
)

# Windows installer for a local SQL Server instance that uses your Windows login.
# On any platform you can instead run `docker compose up` (see README).
# The app creates the database if needed, installs the schema and demo data, and applies migrations.
$ErrorActionPreference = 'Stop'
$encrypt = if ($Server.StartsWith('(localdb)\', [StringComparison]::OrdinalIgnoreCase)) { 'False' } else { 'True' }
$env:ConnectionStrings__Marketplace = "Server=$Server;Database=$Database;Integrated Security=True;Encrypt=$encrypt;TrustServerCertificate=True"
$env:Database__SeedDemoData = if ($NoDemoData) { 'false' } else { 'true' }
dotnet run --project (Join-Path $PSScriptRoot '..\Marketplace.csproj') -c Release -- --setup-only
if ($LASTEXITCODE -ne 0) { throw 'Database setup failed.' }
Write-Host "Done. Use $Database as the database name in Dawra's connection string."
