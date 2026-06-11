for ($i = 0; $i -le 9; $i++) {
    $f = "C:\StreamerBot\Data\action_${i}_final.cs"
    if (Test-Path $f) {
        $lines = (Get-Content $f).Count
        Write-Output "OK: action_${i}_final.cs ($lines lines)"
    } else {
        Write-Output "MISSING: action_${i}_final.cs"
    }
}
