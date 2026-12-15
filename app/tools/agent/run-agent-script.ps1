<#
.SYNOPSIS
    Failure-only agent scripts for the CrawlForge workspace (AH-13).

.DESCRIPTION
    Runs one of the agent:* checks declared in app/package.json, tees the full
    output (stdout + stderr) to a log under app/tools/agent/logs/ (gitignored)
    and prints exactly ONE pass line on success. On failure it prints the first
    actionable error line (file + message) instead of the wall of output, plus
    the log path.

    dotnet commands run with working directory app/ so app/global.json
    (10.0.404, rollForward latestFeature) pins the SDK. CF_AGENT_ID is honoured
    from the environment (per-agent obj/bin isolation); this script never sets
    or clears it and never touches global.json.

    NO_COLOR=1 is set for every child process so logs and console stay plain.

.PARAMETER Task
    dotnet-build | dotnet-test | typecheck | test-frontend | test-electron

.EXAMPLE
    pwsh -NoProfile -File app/tools/agent/run-agent-script.ps1 -Task dotnet-build
    (normally invoked through app/package.json: npm run agent:dotnet:build)
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('dotnet-build', 'dotnet-test', 'typecheck', 'test-frontend', 'test-electron')]
    [string]$Task
)

$ErrorActionPreference = 'Stop'

# Deterministic, colour-free output for agents (inherited by every child process).
$env:NO_COLOR = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$script:AppRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script:LogRoot = Join-Path $PSScriptRoot 'logs'

# Each task is one command; the wrapper owns logging, pass lines and failure
# extraction. dotnet tasks need the wrapper for the app/ working directory
# (global.json SDK pin) and the JS tasks reuse it for the same compact contract.
$tasks = @{
    'dotnet-build'   = @{
        Label   = 'agent:dotnet:build'
        File    = 'dotnet'
        ArgList = @('build', 'CrawlForge.sln', '-v', 'q', '--nologo')
        WorkDir = $script:AppRoot
    }
    'dotnet-test'    = @{
        Label   = 'agent:dotnet:test'
        File    = 'dotnet'
        ArgList = @('test', 'CrawlForge.sln', '--nologo', '--logger', 'console;verbosity=minimal')
        WorkDir = $script:AppRoot
    }
    'typecheck'      = @{
        Label   = 'agent:typecheck'
        File    = 'npm'
        ArgList = @('run', 'typecheck')
        WorkDir = $script:AppRoot
    }
    # The frontend workspace's vite.config.ts is the canonical vitest entry: it
    # discovers both src/frontend/** and ../../tests/frontend/** suites.
    'test-frontend'  = @{
        Label   = 'agent:test:frontend'
        File    = 'npm'
        ArgList = @('run', 'test', '--workspace', '@crawlforge/frontend')
        WorkDir = $script:AppRoot
    }
    # src/electron holds the real shell suites; tests/electron is a placeholder
    # and must still exit 0 with a clear pass line (vitest --passWithNoTests).
    'test-electron'  = @{
        Label   = 'agent:test:electron'
        File    = 'npm'
        ArgList = @('run', 'test', '--workspace', '@crawlforge/electron', '--workspace', '@crawlforge/tests-electron')
        WorkDir = $script:AppRoot
    }
}

function Get-PassDetail {
    param([string]$TaskName, [string]$Content)
    switch ($TaskName) {
        'dotnet-build' {
            $warn = [regex]::Match($Content, '(?m)^\s*(\d+) Warning\(s\)')
            $err = [regex]::Match($Content, '(?m)^\s*(\d+) Error\(s\)')
            if ($warn.Success -and $err.Success) {
                return "solution built, $($warn.Groups[1].Value) warnings, $($err.Groups[1].Value) errors"
            }
            return 'solution built'
        }
        'dotnet-test' {
            $passed = 0
            $failed = 0
            foreach ($m in [regex]::Matches($Content, 'Failed:\s*(\d+),\s*Passed:\s*(\d+)')) {
                $failed += [int]$m.Groups[1].Value
                $passed += [int]$m.Groups[2].Value
            }
            return "$passed tests passed, $failed failed"
        }
        { $_ -in @('test-frontend', 'test-electron') } {
            $passed = 0
            $failed = 0
            $files = 0
            foreach ($m in [regex]::Matches($Content, '(?m)^\s*Tests\s+(.+)$')) {
                $p = [regex]::Match($m.Groups[1].Value, '(\d+)\s+passed')
                if ($p.Success) { $passed += [int]$p.Groups[1].Value }
                $f = [regex]::Match($m.Groups[1].Value, '(\d+)\s+failed')
                if ($f.Success) { $failed += [int]$f.Groups[1].Value }
            }
            foreach ($m in [regex]::Matches($Content, '(?m)^\s*Test Files\s+(.+)$')) {
                $p = [regex]::Match($m.Groups[1].Value, '(\d+)\s+passed')
                if ($p.Success) { $files += [int]$p.Groups[1].Value }
            }
            return "$passed tests passed in $files test files, $failed failed"
        }
        'typecheck' { return 'all workspaces typecheck clean' }
    }
    return 'completed with exit code 0'
}

function Get-ActionableFailure {
    param([string]$TaskName, [string[]]$Lines)

    # Ordered by usefulness: compiler diagnostics with a file first, then test
    # runner FAIL lines, then .NET failed-test names, then a generic fallback.
    $patterns = @(
        '^(?<file>[A-Za-z]:[\\/][^\s]*?\.(?:ts|tsx|js|jsx|mjs|cjs))\((?<line>\d+),\d+\):\s*(?<msg>error\s+TS\d+:.*)$',
        '^(?<file>[^\s].*?\.(?:ts|tsx|js|jsx|mjs|cjs))\((?<line>\d+),\d+\):\s*(?<msg>error\s+TS\d+:.*)$',
        '^(?<file>[^\s].*?\.(?:cs|csproj|props|targets|fs))\((?<line>\d+),\d+\):\s*(?<msg>error\s+[A-Z]+\d+:.*)$',
        '^(?<file>[^\s].*?\.(?:ts|tsx)):(?<line>\d+):\d+\s*-\s*(?<msg>error.*)$',
        '^\s*(?<msg>error\s+[A-Z]+\d+:.*?)(?:\s*\[(?<file>[^\]]+)\])?$',
        '^\s*(?<msg>MSBUILD\s*:\s*error.*)$',
        '^\s*FAIL\s+(?<file>[^\s>]+)(?:\s+>\s+(?<msg>.*))?$',
        '^\s*Failed\s+(?<file>\S+)\s+\[.*$',
        '^\s*×\s+(?<msg>.*)$',
        '^\s*→\s+(?<msg>.*)$',
        '^\s*(?<msg>(?:AssertionError|Error|TypeError|ReferenceError|SyntaxError)[^:]*:.*)$',
        '^\s*(?<msg>.*\b(?:error|failed)\b.*)$'
    )

    foreach ($pattern in $patterns) {
        for ($i = 0; $i -lt $Lines.Count; $i++) {
            $line = $Lines[$i] -replace "`e\[[0-9;]*m", ''
            $m = [regex]::Match($line, $pattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
            if (-not $m.Success) { continue }

            $file = if ($m.Groups['file'].Success) { $m.Groups['file'].Value.Trim() } else { '' }
            $msg = if ($m.Groups['msg'].Success) { $m.Groups['msg'].Value.Trim() } else { '' }

            # .NET failed tests: pull the message out of the following
            # "Error Message:" block instead of leaving just the test name.
            if (-not $msg -and $file -and $line -match '^\s*Failed\s') {
                for ($j = $i + 1; $j -lt [Math]::Min($i + 20, $Lines.Count); $j++) {
                    if ($Lines[$j] -match '^\s*Error Message:\s*$') {
                        for ($k = $j + 1; $k -lt [Math]::Min($j + 10, $Lines.Count); $k++) {
                            if ($Lines[$k].Trim()) { $msg = $Lines[$k].Trim(); break }
                        }
                        break
                    }
                }
            }

            # vitest FAIL lines: append the first concrete error line that follows.
            if ($file -and $line -match '^\s*FAIL\s') {
                for ($j = $i + 1; $j -lt [Math]::Min($i + 20, $Lines.Count); $j++) {
                    $next = $Lines[$j] -replace "`e\[[0-9;]*m", ''
                    $nm = [regex]::Match($next, '^\s*(?:→\s*)?(?<msg>(?:AssertionError|Error|TypeError|ReferenceError|SyntaxError)[^:]*:.*)$')
                    if ($nm.Success) { $err = $nm.Groups['msg'].Value.Trim(); $msg = if ($msg) { "$msg - $err" } else { $err }; break }
                }
            }

            if ($file -and $msg) { $text = "${file}: $msg" }
            elseif ($file) { $text = $file }
            else { $text = $msg }
            if ($text.Length -gt 500) { $text = $text.Substring(0, 500) + ' ...' }
            return $text
        }
    }
    return 'no actionable error line found; see the full log'
}

# --- run ---------------------------------------------------------------------

$spec = $tasks[$Task]
New-Item -ItemType Directory -Path $script:LogRoot -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$logFile = Join-Path $script:LogRoot ("{0}-{1}.log" -f $Task, $stamp)

$sw = [System.Diagnostics.Stopwatch]::StartNew()
$exitCode = 1
Push-Location $spec.WorkDir
try {
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $argList = $spec.ArgList
    # Native stderr arrives as ErrorRecord objects when merged; ToString() keeps
    # the original line text so the log stays line-oriented and parseable.
    & $spec.File @argList 2>&1 |
        ForEach-Object { if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.ToString() } else { $_ } } |
        Tee-Object -FilePath $logFile |
        Out-Null
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $prevEap
} catch {
    ($_ | Out-String) | Add-Content -LiteralPath $logFile -Encoding utf8
    $exitCode = 1
} finally {
    Pop-Location
    $sw.Stop()
}
if ($null -eq $exitCode) { $exitCode = 1 }
$elapsed = [int]$sw.Elapsed.TotalSeconds

$content = if (Test-Path -LiteralPath $logFile) { Get-Content -LiteralPath $logFile -Raw } else { '' }

if ($exitCode -eq 0) {
    $detail = Get-PassDetail -TaskName $Task -Content $content
    Write-Host ("PASS {0} - {1} ({2}s)  log: {3}" -f $spec.Label, $detail, $elapsed, $logFile)
    exit 0
}

$lines = if (Test-Path -LiteralPath $logFile) { Get-Content -LiteralPath $logFile } else { @() }
$failure = Get-ActionableFailure -TaskName $Task -Lines $lines
Write-Host ("FAIL {0} - {1}" -f $spec.Label, $failure)
Write-Host ("     full log: {0}" -f $logFile)
exit $exitCode

