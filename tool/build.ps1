# fsnceviri.exe'yi derler. SDK gerekmez: Windows'taki .NET Framework 4 C# derleyicisini (csc.exe) kullanir.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe bulunamadi: $csc" }
New-Item -ItemType Directory -Force (Join-Path $here 'bin') | Out-Null
& $csc /nologo /optimize /utf8output /codepage:65001 /r:System.IO.Compression.dll `
    "/out:$here\bin\fsnceviri.exe" "$here\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "derleme basarisiz" }
# test yardimcilari
& $csc /nologo /optimize /utf8output /codepage:65001 /r:System.IO.Compression.dll `
    "/out:$here\bin\roundtrip.exe" "$here\test\RoundTrip.cs" "$here\src\Xp3.cs" "$here\src\TextCodec.cs"
& $csc /nologo /utf8output /codepage:65001 "/out:$here\bin\pocompare.exe" "$here\test\PoCompare.cs" "$here\src\Po.cs"
# ceviri ajani yardimcisi
& $csc /nologo /optimize /utf8output /codepage:65001 "/out:$here\bin\ajan.exe" "$here\ajan\Ajan.cs" "$here\src\Po.cs"
if ($LASTEXITCODE -ne 0) { throw "ajan derlemesi basarisiz" }
Write-Host "Tamam: $here\bin\fsnceviri.exe"
