# Fails when an env file that local tooling loads points at production or holds a forbidden key.
# Never prints values. `.env-production-*` files are reference copies no tool loads: reported, not scanned.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$forbiddenHosts = 'neon\.tech|supabase|onrender\.com'
$forbiddenKeys = '^(ConnectionStrings__\w+|DB_CONNECTION_STRING|MIGRATION_DB_CONNECTION_STRING|Database__\w+|DATABASE_URL|Jwt__SecretKey|Billing__SePayApiKey|PlatformBilling__SePayApiKey|Observability__DiagnosticsApiKey|VITE_WEB3FORMS_ACCESS_KEY)$'
$script:failed = $false
function Write-Failure([string]$message) { Write-Output "FAIL  $message"; $script:failed = $true }

$files = foreach ($dir in @($root, (Join-Path $root 'web'))) {
    Get-ChildItem -LiteralPath $dir -File -Force |
        Where-Object { ($_.Name -eq '.env' -or $_.Name -like '.env.*') -and $_.Name -notlike '*.example' }
}
foreach ($file in $files) {
    $name = $file.FullName.Substring($root.Length + 1)
    foreach ($line in [System.IO.File]::ReadAllLines($file.FullName)) {
        $text = $line.Trim() -replace '^export\s+', ''
        if ($text -eq '' -or $text.StartsWith('#')) { continue }
        if ($text -match $forbiddenHosts) { Write-Failure "$name contains a production host (neon.tech / supabase / onrender.com)" }
        $separator = $text.IndexOf('=')
        if ($separator -lt 1) { continue }
        $key = $text.Substring(0, $separator).Trim()
        $value = $text.Substring($separator + 1).Trim().Trim('"', "'")
        if ($value -and $key -match $forbiddenKeys) { Write-Failure "$name defines forbidden key $key" }
        if ($key -eq 'VITE_API_BASE_URL' -and $value -and $value -ne '/api/v1') { Write-Failure "$name must set VITE_API_BASE_URL=/api/v1" }
    }
    Write-Output "scanned $name"
}
Get-ChildItem -LiteralPath $root -File -Force -Filter '.env-production*' | ForEach-Object {
    Write-Output "note  $($_.Name) is a production reference copy; never load it locally"
}
foreach ($key in 'VITE_API_BASE_URL', 'ConnectionStrings__Database', 'DATABASE_URL') {
    if ([Environment]::GetEnvironmentVariable($key) -match $forbiddenHosts) { Write-Failure "shell variable $key points at production" }
}
if ($script:failed) { exit 1 }
Write-Output 'OK    local environment is safe'
exit 0
