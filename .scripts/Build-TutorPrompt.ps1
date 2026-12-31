#!/usr/bin/env pwsh
#Requires -Version 7.6

<#
.SYNOPSIS
Checks the tutor's rule files and joins them into one prompt.

.DESCRIPTION
Each rule is one line with an ID, such as "- [cue.repeat] ...". The script joins the shared rules, the teaching
method, one language and one exercise, removes the IDs and fills in the two languages. It writes the result to
the built folder, ready to publish to Agentizr. It never contacts a service.

The build fails for a missing or duplicate ID, a rule that is not in rules-map.md, an unknown tool, a language
named in a shared rule, an overlong rule, or a spoken command that differs from the app's Commands page.

.PARAMETER Exercise
Name of a file in the exercises folder, without its extension.

.PARAMETER TargetLanguage
Language being learnt, such as de-DE. Needs a matching file in the languages folder.

.PARAMETER LearnerLanguage
Language the tutor speaks to the learner, such as en-GB.

.PARAMETER PromptRoot
Folder that holds the rule files. Defaults to the repository's prompts folder.

.PARAMETER CommandsPage
The app page that lists the spoken commands.

.EXAMPLE
./.scripts/Build-TutorPrompt.ps1

.EXAMPLE
./.scripts/Build-TutorPrompt.ps1 -Exercise vocabulary-check -LearnerLanguage fr-FR
#>
[CmdletBinding()]
param(
    [ValidatePattern('^[a-z0-9-]+$')]
    [string] $Exercise = 'sentence-building',

    [ValidatePattern('^[a-z]{2,3}-[A-Z]{2}$', Options = 'None')]
    [string] $TargetLanguage = 'de-DE',

    [ValidatePattern('^[a-z]{2,3}-[A-Z]{2}$', Options = 'None')]
    [string] $LearnerLanguage = 'en-GB',

    [string] $PromptRoot = (Join-Path $PSScriptRoot '../prompts'),

    [string] $CommandsPage = (Join-Path $PSScriptRoot '../src/CasCap.App.Maui/Pages/CommandsPage.xaml')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3.0

$idPattern = '^((?:- |\d+\. )?)\[([a-z0-9]+(?:[.-][a-z0-9]+)+)\] '
$maximumRuleLength = 320
$tools = 'get_learner_profile', 'get_recent_mistakes', 'get_due_vocabulary', 'add_vocabulary',
    'record_vocabulary_review', 'record_mistake', 'set_learner_level', 'get_current_datetime_state'
# Agentizr sends these. See RealtimeLifecycleRequest and RealtimeCallSession.
$notices = 'muted', 'unmuted', 'disconnected', 'reconnected', 'resumed', 'endingSoon' | ForEach-Object { "Lifecycle: $_" }
# Other languages use their plain name, such as German for de-DE.
$regionalNames = @{ 'en-GB' = 'British English'; 'en-US' = 'American English'; 'pt-BR' = 'Brazilian Portuguese' }
# Explains that the quoted phrases are in English, so it has to name the language.
$mayNameLanguage = @('job.phrases')

function Read-PromptText([string] $Path) {
    [IO.File]::ReadAllText($Path).Replace("`r`n", "`n")
}

function Get-LanguageName([string] $Code) {
    if ($regionalNames.ContainsKey($Code)) { return $regionalNames[$Code] }
    try { [Globalization.CultureInfo]::GetCultureInfo($Code, $true).Parent.EnglishName }
    catch [Globalization.CultureNotFoundException] { throw "$Code is not a known language code. Use one such as de-DE." }
}

function Get-RuleError([string[]] $Files, [string[]] $SharedFiles, [string] $Root) {
    $mapped = @([regex]::Matches((Read-PromptText (Join-Path $Root 'rules-map.md')), '(?m)^\| ([a-z0-9]+\.[a-z0-9.-]+) \|') |
        ForEach-Object { $_.Groups[1].Value })
    $languages = @(Get-ChildItem (Join-Path $Root 'languages') -Filter *.md | ForEach-Object { Get-LanguageName $_.BaseName }) + 'English'
    $languagePattern = '(?i)\b(' + (($languages | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')\b'
    $seen = [Collections.Generic.HashSet[string]]::new()

    foreach ($file in $Files) {
        foreach ($line in (Read-PromptText (Join-Path $Root $file)).Split("`n")) {
            if (!$line -or $line.StartsWith('#')) { continue }
            $match = [regex]::Match($line, $idPattern)
            if (!$match.Success) { "${file}: no rule ID: $line"; continue }
            $id = $match.Groups[2].Value
            if (!$seen.Add($id)) { "${file}: duplicate rule $id" }
            if ($id -notin $mapped) { "${file}: $id is missing from rules-map.md" }
            if ($line.Length -gt $maximumRuleLength) { "${file}: $id is $($line.Length) characters; split it" }
            if ($file -in $SharedFiles -and $id -notin $mayNameLanguage -and $line -match $languagePattern) {
                "${file}: $id names $($Matches[1]); use a language placeholder"
            }
            foreach ($tool in [regex]::Matches($line, '\b[a-z]+(?:_[a-z]+)+\b')) {
                if ($tool.Value -notin $tools) { "${file}: $id uses unknown tool $($tool.Value)" }
            }
        }
    }
    $mapped | Where-Object { !$seen.Contains($_) } | ForEach-Object { "rules-map.md: $_ has no rule" }
    $mapped | Group-Object | Where-Object Count -gt 1 | ForEach-Object { "rules-map.md: duplicate $($_.Name)" }
}

function Get-AppContractError([string] $AppRules, [string] $Page) {
    $commands = @([regex]::Matches((Read-PromptText $Page), 'Text="(Tutor [^"]+)" FontAttributes') |
        ForEach-Object { $_.Groups[1].Value -split ' or ' })
    if (!$commands.Count) { 'CommandsPage.xaml: no spoken commands found' }
    $known = $commands + $notices
    $known | Where-Object { !$AppRules.Contains("`"$_`"") } | ForEach-Object { "app.md: does not handle $_" }
    [regex]::Matches($AppRules, '"(Tutor [a-z ]+|Lifecycle: \w+)"') | ForEach-Object { $_.Groups[1].Value } |
        Where-Object { $_ -cnotin $known } | ForEach-Object { "app.md: the app does not know $_" }
}

function Invoke-Build {
    $root = (Resolve-Path -LiteralPath $PromptRoot).Path
    if ($TargetLanguage -eq $LearnerLanguage) { throw 'Choose two different languages.' }
    $targetName = Get-LanguageName $TargetLanguage
    $learnerName = Get-LanguageName $LearnerLanguage
    $exerciseFiles = @(Get-ChildItem (Join-Path $root 'exercises') -Filter *.md | ForEach-Object { "exercises/$($_.Name)" })
    $languageFiles = @(Get-ChildItem (Join-Path $root 'languages') -Filter *.md | ForEach-Object { "languages/$($_.Name)" })
    $languageFile = "languages/$TargetLanguage.md"
    $exerciseFile = "exercises/$Exercise.md"
    if ($languageFile -notin $languageFiles) {
        throw "Write $languageFile first: $targetName needs its own hints and A1 to B1 topics."
    }
    if ($exerciseFile -notin $exerciseFiles) { throw "There is no $exerciseFile." }

    $common = 'job.md', 'app.md', 'core.md', 'methods/recall-first.md'
    $problems = @(
        Get-RuleError -Files ($common + $languageFiles + $exerciseFiles) -SharedFiles ($common + $exerciseFiles) -Root $root
        Get-AppContractError -AppRules (Read-PromptText (Join-Path $root 'app.md')) -Page $CommandsPage
    )
    if ($problems.Count) { throw "The prompt has $($problems.Count) problem(s):`n$($problems -join "`n")" }

    # Every source file has its own title; only the first stays a top-level heading in the prompt.
    $sections = $common + $languageFile + $exerciseFile | ForEach-Object {
        $section = (Read-PromptText (Join-Path $root $_)).Trim()
        $_ -eq 'job.md' ? $section : $section -replace '(?m)^# ', '## '
    }
    $text = [regex]::Replace(($sections -join "`n`n"), "(?m)$idPattern", '$1')
    $text = $text.Replace('{{TargetLanguage}}', $targetName).Replace('{{LearnerLanguage}}', $learnerName) + "`n"
    if ($text.Contains('{{')) { throw 'The prompt still contains an unknown placeholder.' }

    $folder = Join-Path $root 'built'
    $null = New-Item -ItemType Directory -Path $folder -Force
    $name = "$Exercise.$TargetLanguage.$LearnerLanguage.md"
    [IO.File]::WriteAllText((Join-Path $folder $name), $text)
    Write-Host "built/${name}: $($text.Length) characters"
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
