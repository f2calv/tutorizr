#Requires -Modules @{ ModuleName = 'Pester'; RequiredVersion = '5.7.1' }

BeforeAll {
    $script:build = Join-Path (Split-Path $PSScriptRoot -Parent) 'Build-TutorPrompt.ps1'

    function Invoke-TutorBuild([string[]] $Arguments = @()) {
        $output = & pwsh -NoProfile -File $build -PromptRoot $prompts -CommandsPage $page @Arguments 2>&1 | Out-String
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = $output }
    }

    function Add-Rule([string] $File, [string] $Line) {
        Add-Content -LiteralPath (Join-Path $prompts $File) -Value $Line
    }
}

Describe 'Build-TutorPrompt' {
    BeforeEach {
        $script:prompts = Join-Path $TestDrive ([guid]::NewGuid().ToString('N'))
        $script:page = Join-Path $prompts 'CommandsPage.xaml'
        'methods', 'languages', 'exercises' | ForEach-Object {
            $null = New-Item -ItemType Directory -Path (Join-Path $prompts $_) -Force
        }
        $files = @{
            'job.md'                   = "# Job`n`n- [job.role] Teach {{TargetLanguage}} in {{LearnerLanguage}}."
            'app.md'                   = "# App`n`n- [app.hint] `"Tutor hint`": give one clue.`n" +
                '- [app.notice] "Lifecycle: muted" "Lifecycle: unmuted" "Lifecycle: disconnected" "Lifecycle: reconnected" "Lifecycle: resumed" "Lifecycle: endingSoon"'
            'core.md'                  = "# Core`n`n1. [core.first] Listen.`n2. [core.second] Use record_mistake once."
            'methods/recall-first.md'  = "# Method`n`n- [method.recall] Ask first."
            'languages/de-DE.md'       = "# German`n`n- [de.verb] German verbs come second."
            'exercises/sentences.md'   = "# Sentences`n`n- [build.step] Change one thing."
            'exercises/words.md'       = "# Words`n`n- [vocab.ask] Ask for one word."
            'rules-map.md'             = (@('| Rule | Cases |', '| --- | --- |') + ('job.role', 'app.hint', 'app.notice', 'core.first',
                    'core.second', 'method.recall', 'de.verb', 'build.step', 'vocab.ask' | ForEach-Object { "| $_ | |" })) -join "`n"
            'definition.json'          = '{"prompt":"Hello","instructionArgumentDefinitions":[{"name":"TargetLanguage","defaultValue":"German","choices":["German"]},{"name":"LearnerLanguage","defaultValue":"British English","choices":["British English","French"]}]}'
            'CommandsPage.xaml'        = '<Label Text="Tutor hint" FontAttributes="Bold" />'
        }
        $files.GetEnumerator() | ForEach-Object { Set-Content -LiteralPath (Join-Path $prompts $_.Key) -Value $_.Value }
    }

    It 'joins only the chosen exercise, without IDs, and keeps the placeholders' {
        $result = Invoke-TutorBuild '-Exercise', 'sentences'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        $text = (Get-Content (Join-Path $prompts 'built/sentences.de-DE.md') -Raw).Replace("`r`n", "`n")
        $text | Should -Match '- Teach \{\{TargetLanguage\}\} in \{\{LearnerLanguage\}\}\.'
        $text | Should -Match '1\. Listen\.\n2\. Use record_mistake once\.'
        $text | Should -Match 'Change one thing'
        [regex]::Matches($text, '(?m)^# ').Count | Should -Be 1
        $text | Should -Not -Match 'Ask for one word|\[[a-z]+\.'
    }

    It 'fails for <Problem>' -ForEach @(
        @{ Problem = 'a rule without an ID'; File = 'core.md'; Line = '- Be kind.'; Message = 'core.md: no rule ID' }
        @{ Problem = 'a duplicate ID'; File = 'core.md'; Line = '- [job.role] Again.'; Message = 'duplicate rule job.role' }
        @{ Problem = 'an unmapped rule'; File = 'core.md'; Line = '- [core.extra] Extra.'; Message = 'core.extra is missing from rules-map.md' }
        @{ Problem = 'a mapped rule that no longer exists'; File = 'rules-map.md'; Line = '| core.gone | |'; Message = 'core.gone has no rule' }
        @{ Problem = 'an unknown tool'; File = 'core.md'; Line = '- [core.tool] Use save_everything.'; Message = 'unknown tool save_everything' }
        @{ Problem = 'a language named in a shared rule'; File = 'core.md'; Line = '- [core.lang] Speak German.'; Message = 'core.lang names German' }
        @{ Problem = 'a problem in an exercise that is not being built'; File = 'exercises/words.md'; Line = '- Unlabelled.'; Message = 'words.md: no rule ID' }
        @{ Problem = 'a command the app does not know'; File = 'app.md'; Line = '- [app.dance] "Tutor dance": dance.'; Message = 'the app does not know Tutor dance' }
        @{ Problem = 'an app command without a rule'; File = 'CommandsPage.xaml'; Line = '<Label Text="Tutor skip" FontAttributes="Bold" />'; Message = 'does not handle Tutor skip' }
    ) {
        Add-Rule $File $Line
        $result = Invoke-TutorBuild '-Exercise', 'sentences'
        $result.ExitCode | Should -Be 1
        ($result.Output -replace '\s+', ' ') | Should -Match ([regex]::Escape($Message))
        Join-Path $prompts 'built' | Should -Not -Exist
    }

    It 'fails for a rule that is too long' {
        Add-Rule 'core.md' "- [core.long] $('x' * 320)"
        (Invoke-TutorBuild '-Exercise', 'sentences').ExitCode | Should -Be 1
    }

    It 'fails for <Problem> in the arguments' -ForEach @(
        @{ Problem = 'an undeclared placeholder'; Old = '"name":"LearnerLanguage"'; New = '"name":"Other"'; Message = '{{LearnerLanguage}} is not declared' }
        @{ Problem = 'an undeclared placeholder in the default prompt'; Old = '"Hello"'; New = '"{{Greeting}}"'; Message = '{{Greeting}} is not declared' }
        @{ Problem = 'an unused argument'; Old = '"name":"LearnerLanguage"'; New = '"name":"Other"'; Message = 'Other is never used' }
        @{ Problem = 'a default that is not a choice'; Old = '"defaultValue":"British English"'; New = '"defaultValue":"Welsh"'; Message = 'default for LearnerLanguage' }
        @{ Problem = 'a target language without its own hints'; Old = '["German"]'; New = '["German","Spanish"]'; Message = 'must offer only German' }
    ) {
        $file = Join-Path $prompts 'definition.json'
        (Get-Content $file -Raw).Replace($Old, $New) | Set-Content $file
        $result = Invoke-TutorBuild '-Exercise', 'sentences'
        $result.ExitCode | Should -Be 1
        ($result.Output -replace '\s+', ' ') | Should -Match ([regex]::Escape($Message))
        Join-Path $prompts 'built' | Should -Not -Exist
    }

    It 'rejects <Code> as a language code' -ForEach @(@{ Code = 'German' }, @{ Code = 'de-de' }, @{ Code = 'zz-ZZ' }) {
        (Invoke-TutorBuild '-Exercise', 'sentences', '-TargetLanguage', $Code).ExitCode | Should -Be 1
        Join-Path $prompts 'built' | Should -Not -Exist
    }

    It 'explains that a new language needs its own file' {
        $result = Invoke-TutorBuild '-Exercise', 'sentences', '-TargetLanguage', 'es-ES'
        $result.ExitCode | Should -Be 1
        ($result.Output -replace '\s+', ' ') | Should -Match 'Write languages/es-ES.md first: Spanish needs'
    }
}
