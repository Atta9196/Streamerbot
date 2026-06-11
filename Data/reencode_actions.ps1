# Re-encode final action .cs files to Base64 and inject into actions.json
# This script reads each action_N_final.cs, encodes to Base64,
# and updates the corresponding action in actions.json

$actionsFile = 'C:\StreamerBot\Data\actions.json'
$backupFile  = 'C:\StreamerBot\Data\actions.json.pre-update-bak'

# Backup first
Copy-Item $actionsFile $backupFile -Force
Write-Output "Backed up actions.json to $backupFile"

# Load the JSON
$jsonText = Get-Content $actionsFile -Raw -Encoding UTF8
$json = $jsonText | ConvertFrom-Json

# Process each action (0-9)
for ($i = 0; $i -le 9; $i++) {
    $csFile = "C:\StreamerBot\Data\action_${i}_final.cs"
    
    if (-Not (Test-Path $csFile)) {
        Write-Output "SKIP: $csFile not found"
        continue
    }
    
    # Read the C# file content
    $csContent = Get-Content $csFile -Raw -Encoding UTF8
    
    # Convert to Base64 (UTF-8 bytes -> Base64 string)
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($csContent)
    $b64 = [System.Convert]::ToBase64String($bytes)
    
    # Update the byteCode in the action
    $json.actions[$i].subActions[0].byteCode = $b64
    
    $actionName = $json.actions[$i].name
    Write-Output "UPDATED: Action $i ($actionName) - $($bytes.Length) bytes -> $($b64.Length) Base64 chars"
}

# Write back the JSON
$outputJson = $json | ConvertTo-Json -Depth 20 -Compress
$outputJson | Out-File $actionsFile -Encoding UTF8 -NoNewline

Write-Output ""
Write-Output "SUCCESS: actions.json updated with all final action scripts."
Write-Output "Backup saved to: $backupFile"

# Verify the JSON is valid
try {
    $verify = Get-Content $actionsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Output "VERIFY: JSON is valid. $($verify.actions.Count) actions found."
} catch {
    Write-Output "ERROR: JSON validation failed! Restoring backup..."
    Copy-Item $backupFile $actionsFile -Force
    Write-Output "Backup restored."
}
