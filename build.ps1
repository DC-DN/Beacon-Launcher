param([string]$JdkHome = $env:JAVA_HOME)
$ErrorActionPreference = 'Stop'
if (!$JdkHome) { throw 'Set JAVA_HOME to a JDK 17 or newer, or pass -JdkHome.' }
$javac = Join-Path $JdkHome 'bin\javac.exe'
$jar = Join-Path $JdkHome 'bin\jar.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach ($tool in @($javac,$jar,$csc)) { if (!(Test-Path -LiteralPath $tool)) { throw "Missing compiler tool: $tool" } }
$build = Join-Path $PSScriptRoot 'build'
$classes = Join-Path $build ('java-' + [Guid]::NewGuid().ToString('N'))
$output = Join-Path $PSScriptRoot 'outputs'
New-Item -ItemType Directory -Path $classes,$output -Force | Out-Null
& $javac --release 17 -encoding UTF-8 -d $classes (Join-Path $PSScriptRoot 'ServerCompatibility.java')
if ($LASTEXITCODE -ne 0) { throw 'Java compilation failed' }
$manifest = Join-Path $build 'MANIFEST.MF'
[IO.File]::WriteAllText($manifest,"Manifest-Version: 1.0`r`nPremain-Class: knox.ServerCompatibility`r`n`r`n",[Text.Encoding]::ASCII)
$helper = Join-Path $build 'KnoxServerCompatibility.jar'
& $jar --create --file $helper --manifest $manifest -C $classes .
if ($LASTEXITCODE -ne 0) { throw 'Java agent packaging failed' }
$version = [regex]::Match([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'AssemblyInfo.cs')),'AssemblyVersion\("(\d+\.\d+)').Groups[1].Value
if (!$version) { throw 'Assembly version missing' }
$exe = Join-Path $output "BeaconLauncher-$version.exe"
$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName)
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/win32icon:$PSScriptRoot\KnoxLauncher.ico" "/resource:$PSScriptRoot\Translations.txt,Knox.Translations" "/resource:$helper,Knox.ServerCompatibility" "/out:$exe" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll @sources
if ($LASTEXITCODE -ne 0) { throw 'C# compilation failed' }
Write-Output "Built: $exe"
