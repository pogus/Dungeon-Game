# rc.ps1 "<clone command>" [label] -> sends a DevCloneRemote command to the clone and prints its ack (90 s max)
param([string]$cmd, [string]$label = "")
$R = "C:\Users\pontu\Desktop\GameDev_repo\Dungeon-Game\Library\VaultKeyMp\remote"
New-Item -ItemType Directory -Force $R | Out-Null
if ($label) { [IO.File]::WriteAllText("$R\label.txt", $label) }
$id = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
[IO.File]::WriteAllText("$R\cmd_$id.tmp", $cmd); Move-Item "$R\cmd_$id.tmp" "$R\cmd_$id.txt"
for ($i = 0; $i -lt 180; $i++) { if (Test-Path "$R\ack_$id.txt") { Get-Content "$R\ack_$id.txt" -Raw; exit 0 }; Start-Sleep -Milliseconds 500 }
"TIMEOUT $cmd"; exit 1
