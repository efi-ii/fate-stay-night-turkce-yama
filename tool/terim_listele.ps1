param([string]$root, [string]$out)
$enc = New-Object System.Text.UTF8Encoding($false)
function U([int[]]$c) { -join ($c | ForEach-Object { [char]$_ }) }
$u = U 252
# Muhur / Muhr kelimeleri (onceki kelimeyle birlikte) ve arma kelimeleri
$rxM = [regex]('(?i)(\S+\s+)?\S*m' + $u + 'h(' + $u + 'r|r)\p{L}*')
$rxA = [regex]'(?i)(\S+\s+)?\barma\p{L}*'
$cm = @{}; $ca = @{}
foreach ($f in Get-ChildItem -LiteralPath (Join-Path $root 'ceviri\po') -Recurse -Filter *.po) {
    foreach ($l in [System.IO.File]::ReadAllLines($f.FullName, $enc)) {
        if (-not $l.StartsWith('msgstr')) { continue }
        foreach ($m in $rxM.Matches($l)) { $k = $m.Value; $cm[$k] = 1 + [int]$cm[$k] }
        foreach ($m in $rxA.Matches($l)) { $k = $m.Value; $ca[$k] = 1 + [int]$ca[$k] }
    }
}
$lines = @('=== MUHUR ===')
$lines += $cm.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { "{0}`t{1}" -f $_.Value, $_.Key }
$lines += '=== ARMA ==='
$lines += $ca.GetEnumerator() | Sort-Object Value -Descending | ForEach-Object { "{0}`t{1}" -f $_.Value, $_.Key }
[System.IO.File]::WriteAllLines($out, $lines, $enc)
