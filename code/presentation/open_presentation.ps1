param([switch]$RefreshOnly)
$ErrorActionPreference = 'Stop'
$assetRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'assets'))
$manifest = Get-Content -LiteralPath (Join-Path $assetRoot 'assets_manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$found = @()
foreach ($group in @('cards','relics','enemies','live')) {
    foreach ($entry in $manifest.$group.PSObject.Properties) {
        $relative = [string]$entry.Value.file
        $target = [IO.Path]::GetFullPath((Join-Path $assetRoot $relative))
        if (-not $target.StartsWith($assetRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Asset path outside assets directory.' }
        if (Test-Path -LiteralPath $target -PathType Leaf) { $found += ('assets/' + $relative.Replace('\','/')) }
    }
}
$json = ConvertTo-Json -InputObject @($found | Sort-Object) -Compress
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $assetRoot 'available_assets.js'), "window.PRESENTATION_ASSETS = $json;`n", $utf8)
if (-not $RefreshOnly) { Start-Process -FilePath (Join-Path $PSScriptRoot 'index.html') }
