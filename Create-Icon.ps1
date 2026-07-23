param(
    [string]$OutputPath = (Join-Path $PSScriptRoot "thunderstore\icon.png")
)

Add-Type -AssemblyName System.Drawing

$bitmap = New-Object System.Drawing.Bitmap 256, 256
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::FromArgb(18, 24, 26))

$groundBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(48, 86, 75))
$graphics.FillEllipse($groundBrush, 18, 205, 220, 31)

$trunks = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(224, 231, 222)), 8
$trunks.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$trunks.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$graphics.DrawLine($trunks, 62, 209, 62, 162)
$graphics.DrawLine($trunks, 128, 209, 128, 119)
$graphics.DrawLine($trunks, 198, 209, 198, 72)

$smallBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(88, 176, 117))
$mediumBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(74, 158, 103))
$largeBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(58, 139, 91))
$graphics.FillEllipse($smallBrush, 35, 132, 54, 50)
$graphics.FillEllipse($mediumBrush, 91, 75, 74, 72)
$graphics.FillEllipse($largeBrush, 151, 22, 94, 91)

$highlight = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(184, 224, 191)), 5
$graphics.DrawEllipse($highlight, 35, 132, 54, 50)
$graphics.DrawEllipse($highlight, 91, 75, 74, 72)
$graphics.DrawEllipse($highlight, 151, 22, 94, 91)

$directory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$bitmap.Save($OutputPath, [System.Drawing.Imaging.ImageFormat]::Png)

$highlight.Dispose()
$largeBrush.Dispose()
$mediumBrush.Dispose()
$smallBrush.Dispose()
$trunks.Dispose()
$groundBrush.Dispose()
$graphics.Dispose()
$bitmap.Dispose()
