# Re-encode actions 1-4 (OpenBet, PlaceBet, LockBet, ResolveBet) into actions.json
$actionsFile = 'C:\StreamerBot\Data\actions.json'

# Load the JSON
$jsonText = Get-Content $actionsFile -Raw -Encoding UTF8
$json = $jsonText | ConvertFrom-Json

# Actions to re-encode: index 1=OpenBet, 2=PlaceBet, 3=LockBet, 4=ResolveBet
$actionFiles = @(
    @{ Index = 1; File = "C:\StreamerBot\Data\action_1_final.cs" },
    @{ Index = 2; File = "C:\StreamerBot\Data\action_2_final.cs" },
    @{ Index = 3; File = "C:\StreamerBot\Data\action_3_final.cs" },
    @{ Index = 4; File = "C:\StreamerBot\Data\action_4_final.cs" }
)

foreach ($entry in $actionFiles) {
    $csContent = Get-Content $entry.File -Raw -Encoding UTF8
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($csContent)
    $b64 = [System.Convert]::ToBase64String($bytes)
    $json.actions[$entry.Index].subActions[0].byteCode = $b64
    $name = $json.actions[$entry.Index].name
    Write-Output "UPDATED: Action $($entry.Index) ($name) - $($bytes.Length) bytes"
}

# Write back
$outputJson = $json | ConvertTo-Json -Depth 20 -Compress
$outputJson | Out-File $actionsFile -Encoding UTF8 -NoNewline

# Verify
try {
    $verify = Get-Content $actionsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Output "VERIFY: JSON is valid. $($verify.actions.Count) actions found."
} catch {
    Write-Output "ERROR: JSON validation failed!"
}
