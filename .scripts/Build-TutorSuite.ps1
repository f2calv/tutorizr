#!/usr/bin/env pwsh
#Requires -Version 7.6

<#
.SYNOPSIS
Turns the tutor's case files into evaluation suites for Agentizr.

.DESCRIPTION
Each file in tests/tutor-cases holds one pack of synthetic conversations. Every turn lists its checks, one good
answer and the bad answers each check must reject. The script writes two files per pack to the artifacts folder:
the suite, and its scripted examples for the offline check. It never contacts a service.

.PARAMETER DefinitionVersion
Published definition versions the suites can be used with. They share the same synthetic tool list.

.PARAMETER CaseRoot
Folder that holds the case files and shared.json.

.PARAMETER OutputRoot
Folder that receives the suites.

.EXAMPLE
./.scripts/Build-TutorSuite.ps1

.EXAMPLE
./.scripts/Build-TutorSuite.ps1 -DefinitionVersion 2026-12-26.1, 2026-12-31.1
#>
[CmdletBinding()]
param(
    [ValidateNotNullOrEmpty()]
    [string[]] $DefinitionVersion = @('2026-12-26.1'),

    [string] $CaseRoot = (Join-Path $PSScriptRoot '../tests/tutor-cases'),

    [string] $OutputRoot = (Join-Path $PSScriptRoot '../artifacts')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3.0

function Read-Json([string] $Path) {
    Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable -Depth 100
}

function Write-Json([string] $Path, [object] $Value) {
    [IO.File]::WriteAllText($Path, (ConvertTo-Json -InputObject $Value -Depth 100).Replace("`r`n", "`n") + "`n")
}

function Convert-Pack([hashtable] $Source, [hashtable] $Shared) {
    $conforming = [ordered]@{}
    $broken = [Collections.Generic.List[object]]::new()
    $descriptions = [ordered]@{}
    $cases = foreach ($case in $Source.cases) {
        if ($descriptions.Contains($case.id)) { throw "$($Source.packId): duplicate case $($case.id)." }
        $descriptions[$case.id] = $case.description
        $conforming[$case.id] = @($case.turns | ForEach-Object { $_.good })
        $number = 0
        $turns = foreach ($turn in $case.turns) {
            $number++
            $checks = @($turn.checks | ForEach-Object { $_.id })
            foreach ($check in $turn.bad.Keys) {
                if ($check -notin $checks) { throw "$($Source.packId)/$($case.id): bad answers name an unknown check $check." }
                foreach ($answer in $turn.bad[$check]) {
                    $broken.Add([ordered]@{ case = $case.id; turn = $number; check = $check; answer = $answer })
                }
            }
            [ordered]@{ userMessage = $turn.userMessage; checks = $turn.checks; toolResponses = $Shared.toolResponses }
        }
        [ordered]@{ id = $case.id; history = @($case.history); turns = @($turns) }
    }
    $surfaces = [ordered]@{}
    $DefinitionVersion | ForEach-Object { $surfaces[$_] = $Shared.tools }

    @{
        Examples = [ordered]@{ conforming = $conforming; broken = $broken }
        Suite    = [ordered]@{
            descriptor = [ordered]@{
                suiteId = $Source.packId; suiteRevision = $Source.revision; displayName = $Source.displayName
                modalities = @('chat'); graderRevision = 'evaluation-v1'; caseDescriptions = $descriptions
            }
            summary    = $Shared.summary
            pack       = [ordered]@{
                schemaVersion = 1; packId = $Source.packId; revision = $Source.revision
                toolSurfaces = $surfaces; cases = @($cases)
            }
        }
    }
}

function Invoke-Build {
    $shared = Read-Json (Join-Path $CaseRoot 'shared.json')
    $files = @(Get-ChildItem -LiteralPath $CaseRoot -Filter 'tutor-*.json')
    if (!$files.Count) { throw "No case files found in $CaseRoot." }
    $built = foreach ($file in $files) {
        $source = Read-Json $file.FullName
        @{ Name = "$($source.packId)-v$($source.revision)"; Cases = $source.cases.Count; Result = Convert-Pack $source $shared }
    }
    $null = New-Item -ItemType Directory -Path $OutputRoot -Force
    foreach ($pack in $built) {
        Write-Json (Join-Path $OutputRoot "$($pack.Name).json") @(, $pack.Result.Suite)
        Write-Json (Join-Path $OutputRoot "$($pack.Name).examples.json") $pack.Result.Examples
        Write-Host "$($pack.Name): $($pack.Cases) cases"
    }
}

if ($MyInvocation.InvocationName -ne '.') {
    try {
        Invoke-Build
        exit 0
    }
    catch {
        Write-Error $_.Exception.Message -ErrorAction Continue
        exit 1
    }
}
