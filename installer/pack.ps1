#Requires -Version 7.3
# Internal packaging step. Invoke package.ps1 at the repo root for a new build.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Compiled,
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$dest = [IO.Path]::GetFullPath($OutputPath)
$payload = Join-Path $Work 'payload'
$zip = Join-Path $Work 'bundle.zip'
$ico = Join-Path $Work 'WinNotice.ico'
$package = Join-Path $Work 'WinNotice-Setup-x64.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -Path $payload -ItemType Directory | Out-Null
Copy-Item -LiteralPath (Join-Path $Compiled 'GameNoticesUI') -Destination $payload -Recurse
$ui = Join-Path $payload 'GameNoticesUI'
$notices = Join-Path $ui 'Licenses'
[IO.Directory]::CreateDirectory($notices) | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination "$notices\WinNotice-GPL-3.0.txt"
$nuget = ((& dotnet nuget locals global-packages --list) -split ': ', 2)[1].Trim()
if ($LASTEXITCODE) { throw 'Unable to locate NuGet packages' }
$runtime = (Get-Content -LiteralPath "$ui\GameNoticesUI.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions
$netVersion = ($runtime.includedFrameworks | Where-Object name -eq Microsoft.NETCore.App).version
$project = [xml](Get-Content -LiteralPath "$repo\GameNoticesUI\GameNoticesUI.csproj" -Raw)
$sdkVersion = ($project.Project.ItemGroup.PackageReference | Where-Object Include -eq Microsoft.WindowsAppSDK).Version
$net = Join-Path $nuget "microsoft.netcore.app.runtime.win-x64\$netVersion"
$sdk = Join-Path $nuget "microsoft.windowsappsdk\$sdkVersion"
Copy-Item -LiteralPath "$net\LICENSE.TXT" -Destination "$notices\dotnet-LICENSE.txt"
Copy-Item -LiteralPath "$net\THIRD-PARTY-NOTICES.TXT" -Destination "$notices\dotnet-NOTICES.txt"
Copy-Item -LiteralPath "$sdk\license.txt" -Destination "$notices\WindowsAppSDK-LICENSE.txt"
Copy-Item -LiteralPath "$sdk\NOTICE.txt" -Destination "$notices\WindowsAppSDK-NOTICE.txt"
foreach ($id in @('game-notices-cn', 'native-toast-zh')) {
    $source = Join-Path $repo "mods\$id.wh.cpp"
    $version = [regex]::Match((Get-Content -LiteralPath $source -Raw), '@version\s+(\S+)').Groups[1].Value
    $base = 'local@{0}_{1}' -f $id, $version
    $dll = Join-Path $Compiled ($base + '_build.dll')
    if (-not (Test-Path $dll -PathType Leaf)) { throw "Missing supported build of $id. Check test results." }
    Copy-Item -LiteralPath $dll -Destination (Join-Path $payload ($base + '_100000.dll'))
    Copy-Item -LiteralPath $source -Destination (Join-Path $payload "local@$id.wh.cpp")
}
& (Join-Path $PSScriptRoot 'icon.ps1') -OutputFile $ico
[IO.Compression.ZipFile]::CreateFromDirectory($payload, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
$hashSource = Join-Path $Work 'Payload.cs'
'namespace WinNotice { internal static class Payload { internal const string Sha256 = "' + $hash + '"; } }' |
    Set-Content -LiteralPath $hashSource -Encoding utf8
$common = @('/nologo', '/platform:x64', '/optimize+', '/codepage:65001', '/warnaserror+',
    '/reference:System.IO.Compression.dll', '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll',
    "/win32icon:$ico", "/win32manifest:$PSScriptRoot\app.manifest", "/resource:$zip,WinNotice.payload",
    "$PSScriptRoot\Deployment.cs", "$PSScriptRoot\Setup.cs", $hashSource)
& $csc '/target:winexe' "/out:$package" @common
if ($LASTEXITCODE) { throw 'Installer compilation failed' }
$check = Start-Process -FilePath $package -ArgumentList '--verify' -WindowStyle Hidden -PassThru -Wait
if ($check.ExitCode) { throw "Embedded payload validation failed: $($check.ExitCode)" }
$test = Join-Path $Work 'TestSetup.exe'
& $csc '/target:exe' '/main:WinNotice.SetupTests' "/out:$test" @common "$repo\tests\setup.cs"
if ($LASTEXITCODE) { throw 'Installer test compilation failed' }
& $test (Join-Path $Compiled 'companion.exe')
if ($LASTEXITCODE) { throw 'Installer integration tests failed' }
[IO.Directory]::CreateDirectory($dest) | Out-Null
Copy-Item -LiteralPath $package -Destination $dest
$final = Join-Path $dest 'WinNotice-Setup-x64.exe'
(Get-FileHash -Algorithm SHA256 -LiteralPath $final).Hash.ToLowerInvariant() + '  WinNotice-Setup-x64.exe' |
    Set-Content -LiteralPath (Join-Path $dest 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Verified setup: $final"
