$j = Get-Content -Path 'C:\StreamerBot\Data\actions.json' -Raw | ConvertFrom-Json
$idx = 0
foreach ($action in $j.actions) {
    $name = $action.name
    Write-Output "=== ACTION $idx : $name ==="
    foreach ($sub in $action.subActions) {
        $b64 = $sub.byteCode
        if ($b64) {
            $decoded = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String($b64))
            $outFile = "C:\StreamerBot\Data\action_${idx}_decoded.cs"
            $decoded | Out-File -FilePath $outFile -Encoding UTF8
            Write-Output "  -> Decoded to $outFile"
        }
    }
    $idx++
}
