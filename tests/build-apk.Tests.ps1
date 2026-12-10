#Requires -Modules @{ ModuleName = 'Pester'; RequiredVersion = '5.7.1' }

BeforeAll {
    $script:sourceShim = Join-Path (Split-Path $PSScriptRoot -Parent) 'build-apk.ps1'
}

Describe 'APK build shim' {
    BeforeEach {
        $script:fixture = Join-Path $TestDrive ([guid]::NewGuid().ToString('N'))
        $script:repo = Join-Path $fixture 'repo'
        $script:fixtureHome = Join-Path $fixture 'home'
        $script:shared = Join-Path $fixture '.github/.github/skills/dotnet-maui/scripts'
        $script:installed = Join-Path $fixtureHome '.copilot/skills/dotnet-maui/scripts'
        New-Item -ItemType Directory -Path $repo, $shared, $installed -Force | Out-Null
        Copy-Item -LiteralPath $sourceShim -Destination (Join-Path $repo 'build-apk.ps1')
        $helper = @'
param(
    [string]$RepositoryRoot, [string]$Project, [string]$TargetFramework, [string]$KeyAlias,
    [string]$KeyVaultKeystoreSecret, [string]$KeyVaultPasswordSecret,
    [string]$OutputDirectory, [string]$Configuration, [switch]$WhatIf
)
@{
    Helper = $PSScriptRoot
    RepositoryRoot = $RepositoryRoot
    OutputDirectory = $OutputDirectory
    Configuration = $Configuration
    WhatIf = $WhatIf.IsPresent
} | ConvertTo-Json | Set-Content -LiteralPath $env:FAKE_APK_LOG
exit 0
'@
        Set-Content -LiteralPath (Join-Path $shared 'Build-Apk.ps1') -Value $helper
        Set-Content -LiteralPath (Join-Path $installed 'Build-Apk.ps1') -Value $helper
        $script:oldHome = $env:HOME
        $script:oldProfile = $env:USERPROFILE
        $script:oldLog = $env:FAKE_APK_LOG
        $env:HOME = $fixtureHome
        $env:USERPROFILE = $fixtureHome
        $env:FAKE_APK_LOG = Join-Path $fixture 'helper.json'
        $script:shim = Join-Path $repo 'build-apk.ps1'
    }

    AfterEach {
        $env:HOME = $oldHome
        $env:USERPROFILE = $oldProfile
        $env:FAKE_APK_LOG = $oldLog
    }

    It 'prefers the shared checkout and forwards build options' {
        $output = Join-Path $fixture 'output'
        & pwsh -NoProfile -File $shim -Configuration Debug -OutputDirectory $output -WhatIf 2>&1 | Out-Null
        $LASTEXITCODE | Should -Be 0
        $result = Get-Content -LiteralPath $env:FAKE_APK_LOG -Raw | ConvertFrom-Json
        $result.Helper | Should -Be $shared
        $result.RepositoryRoot | Should -Be $repo
        $result.OutputDirectory | Should -Be $output
        $result.Configuration | Should -Be 'Debug'
        $result.WhatIf | Should -BeTrue
    }

    It 'uses the installed helper when the shared checkout is unavailable' {
        Remove-Item -LiteralPath (Join-Path $shared 'Build-Apk.ps1')
        & pwsh -NoProfile -File $shim 2>&1 | Out-Null
        $LASTEXITCODE | Should -Be 0
        $result = Get-Content -LiteralPath $env:FAKE_APK_LOG -Raw | ConvertFrom-Json
        $result.Helper | Should -Be $installed
    }
}
