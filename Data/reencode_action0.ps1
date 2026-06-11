# Re-encode ONLY action 0 (Watch Time) into actions.json
$actionsFile = 'C:\StreamerBot\Data\actions.json'
$backupFile  = 'C:\StreamerBot\Data\actions.json.pre-watchtime-fix-bak'

# Backup first
Copy-Item $actionsFile $backupFile -Force
Write-Output "Backed up actions.json"

# Load the JSON
$jsonText = Get-Content $actionsFile -Raw -Encoding UTF8
$json = $jsonText | ConvertFrom-Json

# Read action_0_final.cs
$csFile = "C:\StreamerBot\Data\action_0_final.cs"
$csContent = Get-Content $csFile -Raw -Encoding UTF8
$bytes = [System.Text.Encoding]::UTF8.GetBytes($csContent)
$b64 = [System.Convert]::ToBase64String($bytes)

# Update action 0
$json.actions[0].subActions[0].byteCode = $b64
$actionName = $json.actions[0].name
Write-Output "UPDATED: Action 0 ($actionName) - $($bytes.Length) bytes -> $($b64.Length) Base64 chars"

# Write back the JSON
$outputJson = $json | ConvertTo-Json -Depth 20 -Compress
$outputJson | Out-File $actionsFile -Encoding UTF8 -NoNewline

# Verify
try {
    $verify = Get-Content $actionsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Output "VERIFY: JSON is valid. $($verify.actions.Count) actions found."
} catch {
    Write-Output "ERROR: JSON validation failed! Restoring backup..."
    Copy-Item $backupFile $actionsFile -Force
    Write-Output "Backup restored."
}
