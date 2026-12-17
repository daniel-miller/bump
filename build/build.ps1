# $PSDefaultParameterValues reaches a script only when it has CmdletBinding.
[CmdletBinding()]
param(
    [string]$Version,

    # Where to deploy, by its name in the deployments file.
    [string]$Environment = "live",

    # The deployments file. It names the Octopus space, project and tenant Bump deploys to, so
    # it lives outside this repo. build\deployments.example.psd1 shows its shape.
    [string]$DeploymentsPath = (Join-Path $PSScriptRoot '..\..\infra\bump\deployments.psd1'),

    # The folder that holds each deployment's Octopus address and key. The default is a
    # placeholder: set your own once, in your profile, with $PSDefaultParameterValues.
    [string]$SecretsPath = 'c:\temp\secrets',

    [switch]$SkipDeploy
)

$ErrorActionPreference = 'Stop'

# The deployment, read before anything is built, so a missing file or a wrong name fails at
# once rather than after the publish.
if (-not (Test-Path $DeploymentsPath)) {
    throw "No deployments file at $DeploymentsPath. Pass -DeploymentsPath; build\deployments.example.psd1 shows its shape."
}
$deployments = Import-PowerShellDataFile $DeploymentsPath
if (-not $deployments.ContainsKey($Environment)) {
    throw "'$Environment' is not a deployment in $DeploymentsPath. It has: $($deployments.Keys -join ', ')."
}
$deployment = $deployments[$Environment]
$OctopusProject = $deployment.Project

$themesDir = $null
if ($deployment.ThemesPath) {
    $themesDir = Join-Path (Split-Path -Parent $DeploymentsPath) $deployment.ThemesPath
    if (-not (Test-Path $themesDir)) { throw "Themes folder not found: $themesDir" }
}

$repoRoot = Split-Path -Parent $PSScriptRoot

# Derive version as "<prefix>.<commitCount>" so every commit gets a unique,
# monotonic patch number. Prefix (major.minor) lives in build/version-prefix.txt
# so a rebase, squash, or convention shift can bump the prefix in-repo without
# editing this script. Override the whole value with -Version when needed.
if (-not $Version) {
    $prefixPath = Join-Path $PSScriptRoot 'version-prefix.txt'
    if (-not (Test-Path $prefixPath)) {
        throw "Version prefix file not found: $prefixPath"
    }
    $prefix = (Get-Content -Path $prefixPath -TotalCount 1).Trim()
    if (-not $prefix) {
        throw "Version prefix file is empty: $prefixPath"
    }
    $commitCount = (& git -C $repoRoot rev-list --count HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $commitCount) {
        throw "Could not derive version from git commit count (git rev-list exit=$LASTEXITCODE)."
    }
    $Version = "$prefix.$commitCount"
}
$solution = Join-Path $repoRoot 'Bump.sln'
$distDir = Join-Path $repoRoot 'dist'
$webDir = Join-Path $repoRoot 'web'

$projects = @(
    @{ Name = 'Bump.Api'; Path = Join-Path $repoRoot 'src\Bump.Api\Bump.Api.csproj' },
    # @{ Name = 'Bump.Sdk'; Path = Join-Path $repoRoot 'src\Bump.Sdk\Bump.Sdk.csproj' },
    @{ Name = 'Bump.Worker'; Path = Join-Path $repoRoot 'src\Bump.Worker\Bump.Worker.csproj' }
)

if (Test-Path $distDir) {
    Remove-Item $distDir -Recurse -Force
}
New-Item -ItemType Directory -Path $distDir | Out-Null

Write-Host "Building web bundle ($Version)..." -ForegroundColor Cyan
Push-Location $webDir
try {
    npm ci --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed." }
    # APP_VERSION is read by vite.config.ts and baked into __APP_VERSION__ so the SPA
    # footer matches the release version instead of the stale package.json.
    $env:APP_VERSION = $Version
    try {
        npm run build --silent
        if ($LASTEXITCODE -ne 0) { throw "vite build failed." }
    }
    finally {
        Remove-Item Env:APP_VERSION -ErrorAction SilentlyContinue
    }
}
finally {
    Pop-Location
}

# The logos and favicons that owner themes name belong to this deployment, not to Bump, so they
# are added to the built site here and answer at /themes/.
if ($themesDir) {
    $siteThemes = Join-Path $webDir 'dist\themes'
    New-Item -ItemType Directory -Path $siteThemes -Force | Out-Null
    Copy-Item -Path (Join-Path $themesDir '*') -Destination $siteThemes -Recurse
}

# The SPA ships as its own Bump.Web package, the root of the Bump site. Bump.Api is a
# child application at /api under it and carries no static files, so a release that
# only changes the SPA never has to redeploy the API.
$webZipPath = Join-Path $distDir "Bump.Web.$Version.zip"
Compress-Archive -Path (Join-Path $webDir 'dist\*') -DestinationPath $webZipPath
$webSize = [math]::Round((Get-Item $webZipPath).Length / 1KB, 1)
Write-Host "  -> $webZipPath ($webSize KB)" -ForegroundColor Green

$env:OCTOPUS_URL = (Get-Content (Join-Path $SecretsPath "$($deployment.SecretsFile)-url.txt") -TotalCount 1).Trim()
$env:OCTOPUS_API_KEY = (Get-Content (Join-Path $SecretsPath "$($deployment.SecretsFile)-key.txt") -TotalCount 1).Trim()
$env:OCTOPUS_SPACE = $deployment.Space

octopus package upload --package $webZipPath --overwrite-mode OverwriteExisting
if ($LASTEXITCODE -ne 0) { throw "octopus package upload failed with exit code $LASTEXITCODE" }

Write-Host "Restoring packages..." -ForegroundColor Cyan
dotnet restore $solution --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw "Restore failed." }

foreach ($project in $projects) {
    $name = $project.Name
    $csproj = $project.Path

    if (-not (Test-Path $csproj)) {
        throw "Project not found: $csproj"
    }

    $publishDir = Join-Path $distDir "$name\publish"
    $zipPath = Join-Path $distDir "$name.$Version.zip"

    Write-Host ""
    Write-Host "Building $name $Version..." -ForegroundColor Cyan

    dotnet publish $csproj `
        --configuration Release `
        --output $publishDir `
        --no-restore `
        --verbosity quiet `
        -p:Version=$Version

    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $name." }

    # Stamp Release:Version into the published appsettings.json so the About page and the
    # probe user agent report the release that was actually installed. Without this the key
    # is hand-maintained and drifts from the assembly version on the very next build.
    $publishedSettings = Join-Path $publishDir 'appsettings.json'
    if (-not (Test-Path $publishedSettings)) {
        throw "Published appsettings.json not found for ${name}: $publishedSettings"
    }
    $settings = Get-Content -Raw -LiteralPath $publishedSettings | ConvertFrom-Json
    if (-not $settings.Release) {
        throw "Published appsettings.json for $name has no Release section to stamp."
    }
    $settings.Release.Version = $Version
    $settings | ConvertTo-Json -Depth 32 | Set-Content -LiteralPath $publishedSettings -Encoding utf8
    Write-Host "  Stamped Release:Version = $Version" -ForegroundColor DarkGray

    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zipPath

    Remove-Item $publishDir -Recurse -Force

    $size = [math]::Round((Get-Item $zipPath).Length / 1KB, 1)
    Write-Host "  -> $zipPath ($size KB)" -ForegroundColor Green

    octopus package upload --package $zipPath --overwrite-mode OverwriteExisting
    if ($LASTEXITCODE -ne 0) { throw "octopus package upload failed with exit code $LASTEXITCODE" }
}

Write-Host ""
Write-Host "Done. Packages:" -ForegroundColor Cyan
Get-ChildItem "$distDir\*.zip" | ForEach-Object { Write-Host "  $($_.Name)" }

if ($SkipDeploy) {
    Write-Host ""
    Write-Host "SkipDeploy set — release/deploy stage skipped." -ForegroundColor Yellow
    return
}

Write-Host ""
Write-Host "Creating release $Version on project $OctopusProject..." -ForegroundColor Cyan
octopus release create --project $OctopusProject --version $Version --ignore-existing --no-prompt
if ($LASTEXITCODE -ne 0) { throw "octopus release create failed with exit code $LASTEXITCODE" }

Write-Host ""
Write-Host "Deploying $Version to $($deployment.Environment)..." -ForegroundColor Cyan
octopus release deploy --project $OctopusProject --version $Version --environment $deployment.Environment --tenant $deployment.Tenant --no-prompt
if ($LASTEXITCODE -ne 0) { throw "octopus release deploy failed with exit code $LASTEXITCODE" }

Write-Host ""
Write-Host "Deployed $OctopusProject $Version to $($deployment.Environment)." -ForegroundColor Green
