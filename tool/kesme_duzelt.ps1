param([string]$root)
# Cins isim terimlerinden sonra gelen kesme isaretini kaldirir (kilitli dosyalara dokunmaz)
$enc = New-Object System.Text.UTF8Encoding($false)
function U([int[]]$c) { -join ($c | ForEach-Object { [char]$_ }) }
# Not: PowerShell degisken adlari buyuk/kucuk harf duyarsizdir; noktasiz i ve buyuk I icin ayri adlar
$u = U 252; $dotless = U 305; $capdot = U 304
$terms = @(
  ('B' + $u + 'y' + $u + ' M' + $u + 'h'),          # Buyu Muhru / Muhurleri
  ('B' + $u + 'y' + $u + ' Devre'),         # Buyu Devresi/Devreleri
  ('B' + $u + 'y' + $u + ' Enerji'),        # Buyu Enerjisi
  ('Ger' + (U 231) + 'eklik K' + $u + 're'),# Gerceklik Kuresi
  ('S' + $dotless + 'n' + $dotless + 'r Alan'),       # Sinir Alani
  ('Asil ' + $capdot + 'mge'),                  # Asil Imge
  ('K' + $dotless + 'r' + $dotless + 'k ' + $capdot + 'mge'),
  ('Komut B' + $u + 'y' + $u),                  # Komut Buyusu / Buyuleri
  ('Kutsal Kase'), ('B' + $u + 'y' + $u + 'k Kase'), ('K' + $u + (U 231) + $u + 'k Kase'),
  ('Kahraman Ruh'),
  ('Hizmetkar'),
  ('Efendi')
)
$q = U 8217
$alt = ($terms | ForEach-Object { [regex]::Escape($_) }) -join '|'
$rx = [regex]('((?:' + $alt + ')[\p{L}]*)[' + $q + "'" + '](\p{L})')
$lockDir = Join-Path $root 'ilerleme\kilit'
$poDir = Join-Path $root 'ceviri\po'
$total = 0
foreach ($f in Get-ChildItem -LiteralPath $poDir -Recurse -Filter *.po) {
    $rel = $f.FullName.Substring($poDir.Length + 1).Replace('\', '_')
    if (Test-Path -LiteralPath (Join-Path $lockDir ($rel + '.lock'))) { continue }
    $lines = [System.IO.File]::ReadAllLines($f.FullName, $enc); $n = 0
    for ($k = 0; $k -lt $lines.Length; $k++) {
        if (-not $lines[$k].StartsWith('msgstr')) { continue }
        $c = $rx.Matches($lines[$k]).Count
        if ($c -gt 0) { $lines[$k] = $rx.Replace($lines[$k], '$1$2'); $n += $c }
    }
    if ($n -gt 0) { $total += $n; [System.IO.File]::WriteAllText($f.FullName, ([string]::Join("`n", $lines) + "`n"), $enc) }
}
"duzeltilen: $total"
