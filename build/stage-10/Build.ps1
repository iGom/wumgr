# CI trigger: validate the Full/Stub binding and postcondition fixes.
[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts/stage-10')
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot '../stage-07/Build.ps1') -OutputDirectory $OutputDirectory -Stage 10
