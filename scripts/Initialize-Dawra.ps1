[CmdletBinding()]
param(
    [string]$SchemaPath,

    [string]$SeedPath,

    [string]$Server = '.\SQLEXPRESS',

    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,79}$')]
    [string]$Database = 'DawraDemo'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data

if (-not $SchemaPath) {
    $SchemaPath = Join-Path $PSScriptRoot '..\database\schema.sql'
}
if (-not $SeedPath) {
    $SeedPath = Join-Path $PSScriptRoot '..\database\demo-data.sql'
}

$schema = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $SchemaPath).ProviderPath)
$seed = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $SeedPath).ProviderPath)
$view = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\database\product-categories.sql'))

# Replace the default database name with a new database chosen by the caller.
$createDatabase = '(?im)^[ \t]*CREATE[ \t]+DATABASE[ \t]+[A-Za-z0-9_]+[ \t]*;?[ \t]*\r?$'
$useDatabase = '(?im)^[ \t]*USE[ \t]+[A-Za-z0-9_]+[ \t]*;?[ \t]*\r?$'
if ([regex]::Matches($schema, $createDatabase).Count -ne 1 -or
    [regex]::Matches($schema, $useDatabase).Count -ne 1 -or
    [regex]::Matches($seed, $useDatabase).Count -ne 1) {
    throw 'Use the bundled Dawra SQL scripts or compatible schema and seed files.'
}
$schema = $schema -replace $createDatabase, '' -replace $useDatabase, ''
$seed = $seed -replace $useDatabase, ''

function Invoke-SqlBatches {
    param($Connection, [string]$Sql, $Transaction = $null)

    $command = $Connection.CreateCommand()
    try {
        $command.Transaction = $Transaction
        $command.CommandTimeout = 120
        foreach ($batch in ($Sql -split '(?im)^[ \t]*GO[ \t]*\r?$')) {
            if ($batch.Trim()) {
                $command.CommandText = $batch
                [void]$command.ExecuteNonQuery()
            }
        }
    } finally {
        $command.Dispose()
    }
}

$connectionString = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
$connectionString['Data Source'] = $Server
$connectionString['Initial Catalog'] = 'master'
$connectionString['Integrated Security'] = $true
# LocalDB runs under the current Windows user over a local named pipe.
$connectionString['Encrypt'] = -not $Server.StartsWith('(localdb)\', [StringComparison]::OrdinalIgnoreCase)
$connectionString['TrustServerCertificate'] = $true
$connection = [System.Data.SqlClient.SqlConnection]::new($connectionString.ConnectionString)
try {
    $connection.Open()
    # CREATE DATABASE fails if the name already exists, before any schema or seed runs.
    Invoke-SqlBatches $connection "CREATE DATABASE [$Database];"
    $connection.ChangeDatabase($Database)
    Write-Host "Installing schema and sample data in $Database..."
    $transaction = $connection.BeginTransaction()
    Invoke-SqlBatches $connection $schema $transaction
    Invoke-SqlBatches $connection $seed $transaction
    Invoke-SqlBatches $connection $view $transaction
    Invoke-SqlBatches $connection -Transaction $transaction -Sql @'
IF NOT EXISTS (SELECT 1 FROM dbo.Users)
   OR NOT EXISTS (SELECT 1 FROM dbo.h_ProductCategories)
    THROW 50000, 'The demo database is missing users or an active product category.', 1;
'@
    $transaction.Commit()
    Write-Host "Done. Use $Database as the database name in Dawra's connection string."
} finally {
    $connection.Dispose()
}
