$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The .NET Framework C# compiler is required.' }
$output = Join-Path $PSScriptRoot 'bin\TrayBattery.exe'
$manifest = Join-Path $PSScriptRoot 'src\app.manifest'
New-Item -ItemType Directory -Force (Split-Path -Parent $output) | Out-Null
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' |
    ForEach-Object { $_.FullName }
& $compiler /nologo /warnaserror+ /optimize+ /target:winexe /platform:anycpu /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32manifest:$manifest" "/out:$output" $sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit $LASTEXITCODE)." }
Write-Output $output
