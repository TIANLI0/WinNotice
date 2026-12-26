#Requires -Version 7.3
# Build WinNotice offline setup from a fresh source build. No elevation required.
[CmdletBinding()]
param([string]$Windhawk, [string]$OutputPath = (Join-Path $PSScriptRoot 'build\release'))
$ErrorActionPreference = 'Stop'
$work = Join-Path $PSScriptRoot ('build\package-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$compiled = Join-Path $work 'compiled'
& (Join-Path $PSScriptRoot 'build.ps1') -SelfContained -BuildPath $compiled -Windhawk $Windhawk
& (Join-Path $PSScriptRoot 'installer\pack.ps1') -Compiled $compiled -Work $work -OutputPath $OutputPath
