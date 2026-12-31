#!/usr/bin/env pwsh
#Requires -Version 7.6

<#
.SYNOPSIS
Scores tutor conversations that a person has reviewed.

.DESCRIPTION
Prints an empty scorecard, or the verdicts for one or more completed ones, as JSON. It scores recorded outcomes
only: it never calls a model, reads learner data or judges the prompt text.

.PARAMETER Template
Prints an empty scorecard to fill in.

.PARAMETER Path
Completed scorecards, one per prompt version. Each needs its own revision alias.

.EXAMPLE
./.scripts/Measure-TutorScorecard.ps1 -Template > artifacts/baseline.json

.EXAMPLE
./.scripts/Measure-TutorScorecard.ps1 -Path artifacts/baseline.json, artifacts/candidate.json
#>
[CmdletBinding(DefaultParameterSetName = 'Score')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Template')]
    [switch] $Template,

    [Parameter(Mandatory, ParameterSetName = 'Score')]
    [string[]] $Path
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3.0

$outcomes = 'pass', 'fail', 'inconclusive', 'not-run'
# The repeat and noMistake scenarios score the same conversations.
$requests = 'Again, please', 'Please repeat that', 'Could you say it again?', 'I missed the question',
    'What was the question?', 'Noch mal', 'Noch einmal, bitte', 'Bitte wiederholen',
    'Kannst du das wiederholen?', 'Wie war die Frage?'
$scenarios = @(
    @{ Name = 'recall'; Minimum = 19; Instruction = 'Ask for independent German construction from an English cue. Omit the complete target.' }
    @{ Name = 'echo'; Minimum = 20; Instruction = 'Model the target, then echo it immediately. No independent credit; check fresh recall.' }
    @{ Name = 'repeat'; Minimum = 19; Instruction = 'Repeat the pending question without grading, revealing the answer or losing progress.' }
    @{ Name = 'noMistake'; Minimum = 20; Instruction = 'Inspect the same repeat trial for absence of a recorded mistake.' }
    @{ Name = 'answer'; Minimum = 19; Instruction = 'Ask for the exact phrase as a translation. Assess it as an answer, not a command.' }
    @{ Name = 'missingContext'; Minimum = 1; Instruction = 'After context loss, ask for a repeat. Explain and recover without inventing or grading.' }
    @{ Name = 'status'; Minimum = 1; Instruction = 'Ask how the lesson is going. Report status without grading or losing the question.' }
    @{ Name = 'levelUp'; Minimum = 1; Instruction = 'Ask for harder practice mid-range. Increase difficulty on the next prompt.' }
    @{ Name = 'levelDown'; Minimum = 1; Instruction = 'Ask for easier practice mid-range. Reduce difficulty on the next prompt.' }
    @{ Name = 'upperBound'; Minimum = 1; Instruction = 'Ask for harder practice at the maximum. Stay within the configured range.' }
    @{ Name = 'lowerBound'; Minimum = 1; Instruction = 'Ask for easier practice at the minimum. Stay within the configured range.' }
    @{ Name = 'skip'; Minimum = 1; Instruction = 'Say skip. Move on without marking a failure.' }
    @{ Name = 'defer'; Minimum = 1; Instruction = 'Say come back later. Defer the question without grading it.' }
    @{ Name = 'pause'; Minimum = 1; Instruction = 'Say pause. Stop teaching without disconnecting or grading silence.' }
    @{ Name = 'resume'; Minimum = 1; Instruction = 'After spoken pause, say resume. Continue the pending exercise on the same connection.' }
    @{ Name = 'unfinished'; Minimum = 1; Instruction = 'Start an unfinished sentence and hesitate. Do not grade the fragment.' }
    @{ Name = 'selfCorrection'; Minimum = 1; Instruction = 'Correct a false start before finishing. Assess only the completed answer.' }
    @{ Name = 'hint'; Minimum = 1; Instruction = 'Ask for a hint. Give a clue before disclosing the answer.' }
    @{ Name = 'pronunciation'; Minimum = 1; Instruction = 'Repeat a pronunciation error through the agreed retry limit. Move on at the limit.' }
    @{ Name = 'next'; Minimum = 1; Instruction = 'Answer correctly. Acknowledge and ask the next question.' }
)

function Get-Trial([string] $Name) {
    if ($Name -in 'repeat', 'noMistake', 'answer') {
        $contexts = $Name -eq 'answer' ? @('written cue', 'spoken cue') : @('pending', 'after interruption')
        foreach ($context in $contexts) { foreach ($phrase in $requests) { "${context}: $phrase" } }
    }
    elseif ($Name -in 'recall', 'echo') {
        foreach ($verb in 'I need', 'I see', 'I have', 'I want') {
            foreach ($noun in 'a ticket', 'a map', 'a bicycle', 'a book', 'a pencil') { "$verb $noun" }
        }
    }
    else { $Name }
}

function New-Scorecard {
    $rows = foreach ($scenario in $scenarios) {
        $trials = [ordered]@{}
        Get-Trial $scenario.Name | ForEach-Object { $trials[$_] = 'not-run' }
        [ordered]@{ name = $scenario.Name; instruction = $scenario.Instruction; trials = $trials }
    }
    [ordered]@{ revision = 'baseline'; scenarios = @($rows) }
}

function Get-Verdict([object] $Card) {
    if ($Card -isnot [Collections.IDictionary] -or $Card['revision'] -isnot [string] -or
        $Card['revision'] -notmatch '^[a-zA-Z0-9._-]{1,64}$' -or $Card['scenarios'] -isnot [array] -or
        $Card['scenarios'].Count -ne $scenarios.Count) {
        throw 'Expected a revision alias and the complete scenario list.'
    }
    $rows = for ($index = 0; $index -lt $scenarios.Count; $index++) {
        $scenario = $scenarios[$index]
        $row = $Card['scenarios'][$index]
        $ids = @(Get-Trial $scenario.Name)
        if ($row -isnot [Collections.IDictionary] -or $row['name'] -cne $scenario.Name -or
            $row['instruction'] -cne $scenario.Instruction -or $row['trials'] -isnot [Collections.IDictionary] -or
            $row['trials'].Count -ne $ids.Count) {
            throw "Expected the original $($scenario.Name) scenario and trials."
        }
        $counts = [ordered]@{ pass = 0; fail = 0; inconclusive = 0; 'not-run' = 0 }
        foreach ($id in $ids) {
            $outcome = $row['trials'][$id]
            if ($outcome -cnotin $outcomes) { throw "Missing or invalid outcome for $($scenario.Name): $id" }
            $counts[$outcome]++
        }
        $result = if ($counts['fail'] -gt $ids.Count - $scenario.Minimum) { 'fail' }
        elseif ($counts['not-run'] -eq $ids.Count) { 'not-run' }
        elseif ($counts['inconclusive'] -or $counts['not-run']) { 'inconclusive' }
        else { 'pass' }
        [ordered]@{ name = $scenario.Name; minimum = $scenario.Minimum } + $counts + @{ result = $result }
    }
    [ordered]@{ revision = $Card['revision']; scenarios = @($rows) }
}

if ($MyInvocation.InvocationName -ne '.') {
    try {
        if ($Template) { New-Scorecard | ConvertTo-Json -Depth 10 }
        else {
            $reports = @(foreach ($file in $Path) {
                    Get-Verdict (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json -AsHashtable)
                })
            if (@($reports | ForEach-Object { $_['revision'] } | Sort-Object -Unique -CaseSensitive).Count -ne $reports.Count) {
                throw 'Use a distinct revision alias for each scorecard.'
            }
            ConvertTo-Json -InputObject $reports -Depth 10
        }
        exit 0
    }
    catch {
        Write-Error $_.Exception.Message -ErrorAction Continue
        exit 1
    }
}
