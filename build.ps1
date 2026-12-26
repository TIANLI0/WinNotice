#Requires -Version 7.3
# Build the two local mods with Windhawk's own x64 toolchain.
# This script never installs the resulting files or changes Windhawk settings.
[CmdletBinding()]
param(
    [string]$Windhawk,
    [string]$EngineVersion,
    [string]$BuildPath = (Join-Path $PSScriptRoot 'build'),
    [switch]$SelfContained,
    [switch]$TestOnly
)
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or -not [Environment]::Is64BitProcess) {
    throw 'Use 64-bit PowerShell 7.3+ on Windows 11 x64.'
}
if (-not $Windhawk) {
    $service = Get-ItemPropertyValue -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services\Windhawk' -Name ImagePath -ErrorAction SilentlyContinue
    if ($service -match '^\s*"?(.+?\\windhawk\.exe)"?(\s|$)') {
        $Windhawk = [IO.Path]::GetDirectoryName([Environment]::ExpandEnvironmentVariables($Matches[1]))
    } else {
        $Windhawk = Join-Path $env:ProgramFiles 'Windhawk'
    }
}
$cc = Join-Path $Windhawk 'Compiler\bin\clang++.exe'
if (-not (Test-Path -LiteralPath $cc -PathType Leaf)) {
    throw 'Windhawk compiler missing. Supply -Windhawk with your Windhawk directory.'
}
if (-not $EngineVersion) {
    $EngineVersion = (Get-Item -LiteralPath (Join-Path $Windhawk 'windhawk.exe')).VersionInfo.ProductVersion
}
$lib = Join-Path $Windhawk "Engine\$EngineVersion\64\windhawk.lib"
if (-not (Test-Path -LiteralPath $lib -PathType Leaf)) {
    throw 'Cannot locate x64 windhawk.lib. Supply -EngineVersion with the version directory under Engine.'
}
$work = [IO.Path]::GetFullPath($BuildPath)
$modules = Join-Path $PSScriptRoot 'mods'
$tests = Join-Path $PSScriptRoot 'tests'
[IO.Directory]::CreateDirectory($work) | Out-Null
$flags = @(
    '-std=c++23', '-DUNICODE', '-D_UNICODE', '-DWINVER=0x0A00', '-D_WIN32_WINNT=0x0A00',
    '-D_WIN32_IE=0x0A00', '-DNTDDI_VERSION=0x0A000008', '-D__USE_MINGW_ANSI_STDIO=0',
    '-DWH_MOD', '-include', 'windhawk_api.h', '-target', 'x86_64-w64-mingw32'
)
$targets = [ordered]@{
    'game-notices-cn' = @('rules', 'modes')
    'native-toast-zh' = @('native-rules')
}
foreach ($id in $targets.Keys) {
    $source = Join-Path $modules "$id.wh.cpp"
    $meta = (Get-Content -LiteralPath $source -TotalCount 40) -join [Environment]::NewLine
    $version = [regex]::Match($meta, '@version\s+(\S+)').Groups[1].Value
    $options = [regex]::Match($meta, '@compilerOptions\s+([^\r\n]+)').Groups[1].Value
    if (-not $version -or -not $options) { throw "Missing metadata for $id" }
    $links = $options.Trim() -split '\s+'
    $defines = @(('-DWH_MOD_ID=L"local@{0}"' -f $id), ('-DWH_MOD_VERSION=L"{0}"' -f $version))
    $supported = $true
    foreach ($name in $targets[$id]) {
        $exe = Join-Path $work "$name.exe"
        & $cc @flags @defines '-DWH_EDITING' -I $modules -O1 -static (Join-Path $tests "$name.cpp") -o $exe @links
        if ($LASTEXITCODE -ne 0) { throw "Compilation failed for $name" }
        & $exe
        if ($id -eq 'native-toast-zh' -and $LASTEXITCODE -eq 2) {
            Write-Warning 'Unsupported Windows classifier. Skipping native-toast-zh for this build.'
            $supported = $false
            break
        }
        if ($LASTEXITCODE -ne 0) { throw "Tests failed for $name" }
    }
    if ($TestOnly -or -not $supported) { continue }
    if ($SelfContained -and $id -eq 'game-notices-cn') {
        & $cc @flags @defines '-DWH_EDITING' -I $modules -O1 -static (Join-Path $tests 'companion.cpp') -o (Join-Path $work 'companion.exe') @links
        if ($LASTEXITCODE -ne 0) { throw 'Compilation failed for companion probe' }
    }
    $dll = Join-Path $work "local@${id}_${version}_build.dll"
    & $cc @flags @defines -O2 -shared $lib $source '-Wl,--export-all-symbols' -o $dll @links
    if ($LASTEXITCODE -ne 0) { throw "Windhawk compilation failed for $id" }
}
if ($TestOnly) { return }
$project = Join-Path $PSScriptRoot 'GameNoticesUI\GameNoticesUI.csproj'
$ui = Join-Path $work 'GameNoticesUI'
$publishArgs = @()
if ($SelfContained) {
    $publishArgs = @('-r', 'win-x64', '--self-contained', 'true', '-p:WindowsAppSDKSelfContained=true')
}
& dotnet publish $project -c Release '-p:Platform=x64' @publishArgs --artifacts-path (Join-Path $work 'artifacts') -o $ui
if ($LASTEXITCODE -ne 0) { throw 'WinUI 3 publication failed' }
foreach ($file in @('GameNoticesUI.exe', 'GameNoticesUI.dll', 'GameNoticesUI.pri', 'FlyoutWindow.xbf', 'App.xbf')) {
    if (-not (Test-Path -LiteralPath (Join-Path $ui $file))) { throw "Missing UI file $file" }
}
Write-Host "Build complete in $work"
