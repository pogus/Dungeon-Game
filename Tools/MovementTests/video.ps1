# Makes a side-by-side MP4 (game camera | side view) from a movement test recording.
# Usage: video.ps1 NAME [speed]    speed 1 = real time, 0.5 = half speed
param([Parameter(Mandatory)][string]$Name, [double]$Speed = 1.0)
$root = Split-Path (Split-Path $PSScriptRoot)
$dir = Join-Path $root "Recordings\MovementTests\$Name"
$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (-not $ffmpeg) { $ffmpeg = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter ffmpeg.exe | Select-Object -First 1 -ExpandProperty FullName }
$rate = 60 * $Speed
$first = (Get-ChildItem "$dir\game" | Sort-Object Name | Select-Object -First 1).BaseName
& $ffmpeg -y -loglevel error -framerate $rate -start_number ([int]$first) -i "$dir\game\%05d.jpg" -framerate $rate -start_number ([int]$first) -i "$dir\side\%05d.jpg" `
    -filter_complex "[0][1]hstack=inputs=2,scale=1600:-2" -c:v libx264 -crf 22 -pix_fmt yuv420p -r 60 "$dir\$Name.mp4"
"$dir\$Name.mp4"
