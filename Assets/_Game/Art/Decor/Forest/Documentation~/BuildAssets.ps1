$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw -Encoding UTF8 |
    ConvertFrom-Json
$atlas = [System.Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'forest_decor_source.png'))
try {
    foreach ($entry in $manifest) {
        $rect = [System.Drawing.Rectangle]::new(
            $entry.AtlasRect[0], $entry.AtlasRect[1], $entry.AtlasRect[2], $entry.AtlasRect[3])
        $sprite = $atlas.Clone($rect, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $sprite.Save((Join-Path $root $entry.File), [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $sprite.Dispose()
        }
    }
}
finally {
    $atlas.Dispose()
}
