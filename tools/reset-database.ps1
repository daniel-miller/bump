param(
    [string]$DbHost = 'localhost',
    [int]$Port = 5432,
    [string]$User = 'postgres',
    [string]$Password = $env:PGPASSWORD,
    [string]$Database = 'bump_work'
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($Password)) {
    throw 'Password required via -Password parameter or PGPASSWORD environment variable.'
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$dbDir = Join-Path $repoRoot 'db\migrations'
$seedCanon = Join-Path $repoRoot 'db\seed-canon.sql'
# One theme seed per custom-hostname board (seed-openscorm-theme.sql,
# seed-cmds-theme.sql); each keys on its owner's hostname from seed-canon.sql.
$seedThemes = @(Get-ChildItem (Join-Path $repoRoot 'db') -Filter 'seed-*-theme.sql' | Sort-Object Name)
$reseed = Join-Path $repoRoot 'db\seed-work.sql'

$env:PGPASSWORD = $Password

$baseArgs = @(
    '-h', $DbHost,
    '-p', $Port,
    '-U', $User,
    '-v', 'ON_ERROR_STOP=1',
    '--quiet',
    '--no-psqlrc'
)

function Invoke-PsqlCommand {
    param(
        [Parameter(Mandatory)] [string]$DbName,
        [Parameter(Mandatory)] [string]$Sql
    )
    # No --single-transaction: DROP/CREATE DATABASE cannot run inside a tx,
    # and single-statement -c calls are already implicitly wrapped by psql.
    psql @baseArgs '-d' $DbName '-c' $Sql
    if ($LASTEXITCODE -ne 0) { throw "psql failed: $Sql" }
}

function Invoke-PsqlFile {
    param(
        [Parameter(Mandatory)] [string]$DbName,
        [Parameter(Mandatory)] [string]$File
    )
    psql @baseArgs '-d' $DbName '--single-transaction' '-f' $File
    if ($LASTEXITCODE -ne 0) { throw "psql failed: $(Split-Path -Leaf $File)" }
}

function Invoke-Migration {
    # Run migration file + history insert in a single transaction,
    # mirroring Bump.Api/Migrations/Migrator.cs.
    param(
        [Parameter(Mandatory)] [string]$DbName,
        [Parameter(Mandatory)] [string]$File
    )
    $name = Split-Path -Leaf $File
    $escaped = $name.Replace("'", "''")
    $body = Get-Content $File -Raw
    $combined = @"
$body
INSERT INTO migration(filename, applied_at) VALUES ('$escaped', now());
"@
    $combined | psql @baseArgs '-d' $DbName '--single-transaction' '-f' '-'
    if ($LASTEXITCODE -ne 0) { throw "psql failed: $name" }
}

Write-Host "Dropping database '$Database'..." -ForegroundColor Cyan
Invoke-PsqlCommand -DbName postgres -Sql "DROP DATABASE IF EXISTS $Database WITH (FORCE);"

Write-Host "Creating database '$Database'..." -ForegroundColor Cyan
Invoke-PsqlCommand -DbName postgres -Sql "CREATE DATABASE $Database;"

Write-Host "Creating migration..." -ForegroundColor Cyan
Invoke-PsqlCommand -DbName $Database -Sql @"
CREATE TABLE IF NOT EXISTS migration (
    filename   text        CONSTRAINT pk_migration PRIMARY KEY,
    applied_at timestamptz NOT NULL DEFAULT now()
);
"@

Write-Host ""
Write-Host "Applying migrations from $dbDir..." -ForegroundColor Cyan

$migrations = Get-ChildItem -Path $dbDir -Filter '*.sql' |
Where-Object { $_.Name -notlike 'seed*' } |
Sort-Object Name

if (-not $migrations) {
    throw "No migration files found in $dbDir."
}

foreach ($m in $migrations) {
    Write-Host "  -> $($m.Name)" -ForegroundColor DarkGray
    Invoke-Migration -DbName $Database -File $m.FullName
}

Write-Host ""
Write-Host "Seeding canon rosters from db\seed-canon.sql..." -ForegroundColor Cyan
Invoke-PsqlFile -DbName $Database -File $seedCanon

foreach ($seedTheme in $seedThemes) {
    Write-Host "Seeding board theme from db\$($seedTheme.Name)..." -ForegroundColor Cyan
    Invoke-PsqlFile -DbName $Database -File $seedTheme.FullName
}

if (Test-Path $reseed) {
    Write-Host "Reseeding from db\seed-work.sql..." -ForegroundColor Cyan
    Invoke-PsqlFile -DbName $Database -File $reseed
}
else {
    Write-Warning "seed-work.sql not found at $reseed - skipping reseed step."
}

Write-Host ""
Write-Host "Database recreated, $($migrations.Count) migrations applied." -ForegroundColor Green
