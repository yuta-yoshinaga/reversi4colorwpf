# Build the app for distribution with the MSBuild of Visual Studio, and copy the files to ship.
# scripts/lint.sh compiles the same sources in another project, only as a check.
param([string]$OutDir = 'artifacts/app', [string]$Version)
$ErrorActionPreference = 'Stop'
if ($PSBoundParameters.ContainsKey('Version') -and $Version -notmatch '^\d+\.\d+\.\d+$') { throw 'build-app: Version must be X.Y.Z.' }
$root = Split-Path $PSScriptRoot -Parent
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'build-app: MSBuild of Visual Studio was not found' }

$bin = Join-Path $root 'Reversi4ColorWpf/bin/Release'
if (Test-Path -LiteralPath $bin) { Remove-Item -LiteralPath $bin -Recurse -Force }
& dotnet restore (Join-Path $root 'tools/WpfBuildCheck/WpfBuildCheck.csproj')
if ($LASTEXITCODE -ne 0) { throw "build-app: dotnet restore failed (exit $LASTEXITCODE)" }
$referenceRoot = Join-Path $env:USERPROFILE '.nuget\packages\microsoft.netframework.referenceassemblies.net461'
$versions = @(Get-ChildItem -LiteralPath $referenceRoot -Directory)
if ($versions.Count -ne 1) { throw "build-app: expected exactly one net461 reference assemblies version, found $($versions.Count)." }
$referenceBuild = Join-Path $versions[0].FullName 'build'
if (-not (Test-Path -LiteralPath $referenceBuild)) { throw "build-app: reference assemblies build directory not found: $referenceBuild" }
# The version is known only at a release, so write it into the source for the build and put the file back.
$assemblyInfo = Join-Path $root 'Reversi4ColorWpf/Properties/AssemblyInfo.cs'
$original = [IO.File]::ReadAllBytes($assemblyInfo)
try {
  if ($Version) {
    $line = [regex]'(?m)^\[assembly: AssemblyFileVersion\("[^"]*"\)\]'
    $text = [IO.File]::ReadAllText($assemblyInfo)
    if ($line.Matches($text).Count -ne 1) { throw 'build-app: expected exactly one AssemblyFileVersion line.' }
    $text = $line.Replace($text, "[assembly: AssemblyFileVersion(`"$Version.0`")]")
    [IO.File]::WriteAllText($assemblyInfo, $text, [Text.UTF8Encoding]::new($true))
  }
  & $msbuild (Join-Path $root 'Reversi4ColorWpf/Reversi4ColorWpf.csproj') '-t:Rebuild' '-nologo' '-v:minimal' '-warnaserror' `
    '-p:Configuration=Release' "-p:TargetFrameworkRootPath=$referenceBuild"
  if ($LASTEXITCODE -ne 0) { throw "build-app: MSBuild failed (exit $LASTEXITCODE)" }
} finally {
  if ($Version) { [IO.File]::WriteAllBytes($assemblyInfo, $original) }
}
if (-not (Test-Path -LiteralPath $bin)) { throw "build-app: build output directory not found: $bin" }
$dlls = @(Get-ChildItem -LiteralPath $bin -Filter *.dll -Recurse)
if ($dlls.Count) { throw "build-app: the app must not need a DLL: $($dlls.Name -join ', ')" }
$exe = Join-Path $bin 'Reversi4ColorWpf.exe'
$config = Join-Path $bin 'Reversi4ColorWpf.exe.config'
if (-not (Test-Path -LiteralPath $exe)) { throw 'build-app: the app executable was not produced.' }
if ($Version -and (Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne "$Version.0") { throw "build-app: executable FileVersion does not equal $Version.0." }
if (-not (Test-Path -LiteralPath $config)) { throw 'build-app: the app config was not produced.' }
$out = if ([IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
New-Item -Path $out -ItemType Directory -Force | Out-Null
Copy-Item $exe, $config -Destination $out
$files = @(Get-ChildItem -LiteralPath $out -File)
if ($files.Count -ne 2 -or @($files.Name | Where-Object { $_ -notin @('Reversi4ColorWpf.exe', 'Reversi4ColorWpf.exe.config') }).Count -ne 0) { throw 'build-app: output must contain only the app executable and config.' }
$files | Format-Table Name, Length
exit 0
