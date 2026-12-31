#Requires -Modules @{ ModuleName = 'Pester'; RequiredVersion = '5.7.1' }

BeforeAll {
    $script:score = Join-Path (Split-Path $PSScriptRoot -Parent) 'Measure-TutorScorecard.ps1'
    $script:template = & pwsh -NoProfile -File $score -Template | Out-String

    function New-Card([string] $Outcome = 'pass') {
        $card = $template | ConvertFrom-Json -AsHashtable
        foreach ($row in $card.scenarios) { foreach ($id in @($row.trials.Keys)) { $row.trials[$id] = $Outcome } }
        $card
    }

    function Set-Outcome([hashtable] $Card, [string] $Name, [string[]] $Outcome) {
        $trials = ($Card.scenarios | Where-Object { $_.name -eq $Name }).trials
        $ids = @($trials.Keys)
        for ($i = 0; $i -lt $Outcome.Count; $i++) { $trials[$ids[$i]] = $Outcome[$i] }
    }

    function Invoke-Score([hashtable[]] $Card) {
        $files = foreach ($item in $Card) {
            $file = Join-Path $TestDrive "$([guid]::NewGuid().ToString('N')).json"
            $item | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $file
            $file
        }
        $output = & pwsh -NoProfile -Command "& '$score' -Path $(($files | ForEach-Object { "'$_'" }) -join ','); exit `$LASTEXITCODE" 2>&1 | Out-String
        $code = $LASTEXITCODE
        $results = @{}
        if (!$code) { ($output | ConvertFrom-Json)[0].scenarios | ForEach-Object { $results[$_.name] = $_.result } }
        [pscustomobject]@{ ExitCode = $code; Output = $output -replace '\s+', ' '; Results = $results }
    }
}

Describe 'Measure-TutorScorecard' {
    It 'passes a clean card, and fails only the control that was ignored' {
        $card = New-Card
        (Invoke-Score $card).Results.Values | Sort-Object -Unique | Should -Be 'pass'
        Set-Outcome $card 'pause' 'fail'
        $results = (Invoke-Score $card).Results
        @($results.Keys | Where-Object { $results[$_] -ne 'pass' }) | Should -Be 'pause'
    }

    It 'allows one miss in twenty, except for credited echoes and recorded mistakes' {
        $card = New-Card
        'echo', 'recall', 'repeat', 'noMistake', 'answer' | ForEach-Object { Set-Outcome $card $_ 'fail' }
        $results = (Invoke-Score $card).Results
        'recall', 'repeat', 'answer' | ForEach-Object { $results[$_] | Should -Be 'pass' }
        'echo', 'noMistake' | ForEach-Object { $results[$_] | Should -Be 'fail' }
        Set-Outcome $card 'answer' 'fail', 'fail'
        (Invoke-Score $card).Results['answer'] | Should -Be 'fail'
    }

    It 'never passes missing or uncertain trials' {
        (Invoke-Score (New-Card 'not-run')).Results['status'] | Should -Be 'not-run'
        $card = New-Card
        Set-Outcome $card 'recall' 'not-run'
        Set-Outcome $card 'repeat' 'inconclusive'
        $results = (Invoke-Score $card).Results
        'recall', 'repeat' | ForEach-Object { $results[$_] | Should -Be 'inconclusive' }
    }

    It 'rejects unknown outcomes, missing scenarios and repeated aliases' {
        $card = New-Card
        Set-Outcome $card 'repeat' 'unknown'
        (Invoke-Score $card).Output | Should -Match 'invalid outcome'
        $short = New-Card
        $short.scenarios = @($short.scenarios | Select-Object -SkipLast 1)
        (Invoke-Score $short).Output | Should -Match 'complete scenario list'
        $twice = Invoke-Score (New-Card), (New-Card)
        $twice.ExitCode | Should -Be 1
        $twice.Output | Should -Match 'distinct revision alias'
    }
}
