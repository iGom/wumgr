[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-08')
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot '../stage-07/Build.ps1') -OutputDirectory $OutputDirectory -Stage 8
