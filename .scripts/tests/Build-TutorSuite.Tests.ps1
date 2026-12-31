#Requires -Modules @{ ModuleName = 'Pester'; RequiredVersion = '5.7.1' }

BeforeAll {
    $script:build = Join-Path (Split-Path $PSScriptRoot -Parent) 'Build-TutorSuite.ps1'

    function Invoke-SuiteBuild([string[]] $Version = @('v1')) {
        $list = ($Version | ForEach-Object { "'$_'" }) -join ','
        $output = & pwsh -NoProfile -Command "& '$build' -CaseRoot '$cases' -OutputRoot '$suites' -DefinitionVersion $list; exit `$LASTEXITCODE" 2>&1 | Out-String
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = $output -replace '\s+', ' ' }
    }

    function Save-Pack([hashtable] $Pack) {
        $Pack | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $cases 'tutor-sample.json')
    }
}

Describe 'Build-TutorSuite' {
    BeforeEach {
        $script:cases = Join-Path $TestDrive ([guid]::NewGuid().ToString('N'))
        $script:suites = Join-Path $cases 'out'
        $null = New-Item -ItemType Directory -Path $cases
        @{ summary = 'Text only.'; toolResponses = @{ lookup = @(, @()) }; tools = @{ schemaVersion = 1; declarations = @() } } |
            ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $cases 'shared.json')
        $script:pack = @{
            packId = 'tutor-sample'; revision = '3'; displayName = 'Sample'
            cases = @(@{
                    id = 'greet'; description = 'Greets.'; history = @()
                    turns = @(
                        @{ userMessage = 'Hi'; checks = @(@{ id = 'polite' }); good = 'Hello.'; bad = @{ polite = @('No.', 'Go away.') } }
                        @{ userMessage = 'Bye'; checks = @(@{ id = 'closing' }); good = 'Goodbye.'; bad = @{} }
                    )
                })
        }
    }

    It 'writes the suite and its examples for every requested version' {
        Save-Pack $pack
        $result = Invoke-SuiteBuild 'v1', 'v2'
        $result.ExitCode | Should -Be 0 -Because $result.Output
        $suite = Get-Content (Join-Path $suites 'tutor-sample-v3.json') -Raw | ConvertFrom-Json -AsHashtable -NoEnumerate
        , $suite | Should -BeOfType [array]
        @($suite[0].pack.toolSurfaces.Keys) | Should -Be 'v1', 'v2'
        $suite[0].descriptor.caseDescriptions.greet | Should -Be 'Greets.'
        , $suite[0].pack.cases[0].history | Should -BeOfType [array]
        $suite[0].pack.cases[0].turns[1].toolResponses.Contains('lookup') | Should -BeTrue
        $suite[0].pack.cases[0].turns[0].Contains('good') | Should -BeFalse
        $examples = Get-Content (Join-Path $suites 'tutor-sample-v3.examples.json') -Raw | ConvertFrom-Json -AsHashtable
        $examples.conforming.greet | Should -Be 'Hello.', 'Goodbye.'
        @($examples.broken | ForEach-Object { "$($_.turn) $($_.check) $($_.answer)" }) | Should -Be '1 polite No.', '1 polite Go away.'
    }

    It 'fails for a repeated case ID without writing anything' {
        $pack.cases = @($pack.cases[0], $pack.cases[0])
        Save-Pack $pack
        $result = Invoke-SuiteBuild
        $result.ExitCode | Should -Be 1
        $result.Output | Should -Match 'duplicate case greet'
        $suites | Should -Not -Exist
    }

    It 'fails when bad answers name a check that does not exist' {
        $pack.cases[0].turns[0].bad = @{ polit = @('No.') }
        Save-Pack $pack
        $result = Invoke-SuiteBuild
        $result.ExitCode | Should -Be 1
        $result.Output | Should -Match 'unknown check polit'
    }
}
