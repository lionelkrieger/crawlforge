<#
.SYNOPSIS
    CrawlForge local gate entry point (AH-22).

.DESCRIPTION
    ONE local entry point for the gates that already exist. It never
    re-implements a gate: -Mode phase delegates to run-phase-gates.ps1, and
    -Mode repo runs the same command strings the phase gate lists and the
    register tooling already use.

    -Mode repo (default) runs, in this order:
      1. backend-build       dotnet build <app>\src\backend\CrawlForge.Host -c Debug
                             (phase-08..16 after_each_wave #1; the launch build step)
      2. frontend-typecheck  cd <app>\src\frontend && npm run typecheck
                             (frontend package.json script; used by phase-12 gates)
      3. governance          dotnet run --project <app>\tools\governance-analyzer
                             -- --root <app>\src --fail-on-violation
                             (every phase's orchestrator_gates)
      4. traceability        python <repo>\audit-work\register\check_traceability.py
      5. buildplan           python <repo>\audit-work\register\check_buildplan.py
    Optional, OFF by default because they are slow on this repo:
      -IncludeDotnetTests     dotnet test <app>\CrawlForge.sln
      -IncludeFrontendTests   cd <app>\src\frontend && npm run test
    Measured evidence for leaving tests out of the default set: the solution
    test suite took 2990 s in the phase-08 gate run of 2026-11-18
    (logs/phase-08-20261118-224122/summary.txt), and the frontend vitest
    workspace exceeded 5 minutes in a probe on 2026-12-15. An entry point that
    takes an hour is not usable as a routine check; the phase gate still runs
    the full suite once per phase. Include them explicitly when you need them.

    -Mode phase -Phase <id> invokes exactly:
        pwsh -NoProfile -File <this dir>\run-phase-gates.ps1 -Phase <id>
    (plus -ListOnly when requested), so the phase's orchestrator_gates command
    list stays single-sourced in buildplan/phases/*.yaml.

    CF_AGENT_ID policy (identical in both modes): run-phase-gates.ps1 refuses
    to run when CF_AGENT_ID is set, because gates must run on the canonical
    build surface. This entry point therefore CLEARS CF_AGENT_ID for the
    duration of the run (after logging that it did) and RESTORES it before
    exiting. Consequence: every build it triggers is canonical (bin/obj without
    the per-agent scope), so do not run two gate runs concurrently. If you
    prefer to manage the variable yourself, unset it before invoking; the
    result is identical.

    Python + PyYAML: the register checks and the phase YAML parser need a
    `python` on PATH with PyYAML importable (`python -c "import yaml"`). The
    script fails with exit code 2 and a clear message when that is missing; it
    never installs anything.

    Logs: app\tools\gates\logs\run-gates-<mode>-<timestamp>\ - one
    <index>-<name>.log per gate plus summary.txt. The final summary prints one
    PASS/FAIL line per gate with its log path.

    Exit codes: 0 = all gates passed; 1 = at least one gate failed;
    2 = usage or prerequisite error.

.PARAMETER Mode
    repo (default) or phase.

.PARAMETER Phase
    Phase id for -Mode phase (e.g. phase-12). Required in that mode.

.PARAMETER ListOnly
    Print the planned gates without executing them. In phase mode the switch
    is passed through to run-phase-gates.ps1.

.PARAMETER IncludeDotnetTests
    Repo mode only: also run `dotnet test` on the solution (slow, see above).

.PARAMETER IncludeFrontendTests
    Repo mode only: also run the frontend vitest workspace (slow, see above).

.EXAMPLE
    pwsh -NoProfile -File app\tools\gates\run-gates.ps1
    pwsh -NoProfile -File app\tools\gates\run-gates.ps1 -Mode phase -Phase phase-12
    pwsh -NoProfile -File app\tools\gates\run-gates.ps1 -Mode phase -Phase phase-12 -ListOnly
#>
[CmdletBinding()]
param(
    [ValidateSet("repo", "phase")]
    [string]$Mode = "repo",
    [string]$Phase,
    [switch]$ListOnly,
    [switch]$IncludeDotnetTests,
    [switch]$IncludeFrontendTests
)

$ErrorActionPreference = "Stop"
$script:GateRoot = $PSScriptRoot                                    # app/tools/gates
$script:AppRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$script:RepoRoot = (Resolve-Path (Join-Path $script:AppRoot "..")).Path
$script:PhaseGateScript = Join-Path $PSScriptRoot "run-phase-gates.ps1"
$script:SummaryPath = $null

function Write-GateLog([string]$Message) {
    $line = "[{0}] {1}" -f (Get-Date -Format "HH:mm:ss"), $Message
    Write-Host $line
    if ($script:SummaryPath) { Add-Content -LiteralPath $script:SummaryPath -Value $line -Encoding utf8 }
}

# --- CF_AGENT_ID policy: clear for the gate run, restore on exit --------------
# run-phase-gates.ps1 aborts when CF_AGENT_ID is set (gates are canonical-surface
# only). This entry point clears it deliberately and restores it before exiting;
# see the header. Repo mode uses the same policy so both modes behave alike.
$script:SavedAgentId = $env:CF_AGENT_ID
if ($script:SavedAgentId) {
    Remove-Item Env:CF_AGENT_ID -ErrorAction SilentlyContinue
    Write-Host "CF_AGENT_ID='$($script:SavedAgentId)' detected - cleared for this gate run (gates run on the canonical surface); restored on exit."
}

function Exit-Gates([int]$Code) {
    if ($script:SavedAgentId) {
        $env:CF_AGENT_ID = $script:SavedAgentId
    }
    exit $Code
}

function Fail-Usage([string]$Message) {
    Write-Host "ERROR: $Message"
    Exit-Gates 2
}

function Get-RelPath([string]$Path) {
    # Repo-relative path for compact summary lines (pure string handling).
    if ($Path.StartsWith($script:RepoRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $Path.Substring($script:RepoRoot.Length).TrimStart('\', '/')
    }
    return $Path
}

function Assert-PythonYaml {
    $ok = $false
    try {
        $null = & python -c "import yaml" 2>&1
        $ok = ($LASTEXITCODE -eq 0)
    } catch { $ok = $false }
    if (-not $ok) {
        Write-Host "ERROR: Python + PyYAML are required (python -c 'import yaml' failed)."
        Write-Host "       Put a Python with PyYAML on PATH (pip install pyyaml), or set PYTHONPATH to a"
        Write-Host "       site-packages directory that contains it. No installs are performed by this script."
        Exit-Gates 2
    }
}

function Get-CommandWorkdir([string]$Cmd) {
    # Same rule as run-phase-gates.ps1: dotnet resolves the SDK from the WORKING
    # DIRECTORY (global.json walk-up), so always run dotnet from app/. Everything
    # else (python register checks, cd-prefixed npm commands) runs from the repo
    # root; cd-prefixed commands set their own directory anyway.
    if ($Cmd -match '^\s*dotnet\b') { return $script:AppRoot }
    return $script:RepoRoot
}

function Restore-TraceabilityFile {
    # check_traceability.py rewrites architecture/TRACEABILITY.md with CRLF line
    # endings (content identical). Same handling as run-phase-gates.ps1: restore
    # the committed file IF AND ONLY IF the diff is CRLF-only; never discard a
    # content change.
    $traceFile = "architecture/TRACEABILITY.md"
    git -C $script:RepoRoot diff --quiet -- $traceFile 2>$null
    if ($LASTEXITCODE -ne 0) {
        git -C $script:RepoRoot diff --ignore-cr-at-eol --quiet -- $traceFile 2>$null
        if ($LASTEXITCODE -eq 0) {
            git -C $script:RepoRoot checkout -- $traceFile 2>$null
            Write-GateLog "check_traceability.py rewrote TRACEABILITY.md with CRLF (content identical) - restored committed LF version."
        } else {
            Write-GateLog "WARNING: TRACEABILITY.md has a CONTENT diff after check_traceability.py - left untouched; investigate (content changes are never discarded)."
        }
    }
}

# --- gate definitions --------------------------------------------------------
# Command strings mirror the phase gate lists / register tooling; the repo root
# is computed from this script's location instead of hard-coding E:\Crawlforge.

function Get-RepoGates {
    $frontend = Join-Path $script:AppRoot "src\frontend"
    $defs = @(
        [pscustomobject]@{
            Name    = "backend-build"
            Command = "dotnet build $(Join-Path $script:AppRoot 'src\backend\CrawlForge.Host') -c Debug"
            Source  = "phase-08..16 after_each_wave #1 (launch-crawlforge.ps1 step 2)"
        },
        [pscustomobject]@{
            Name    = "frontend-typecheck"
            Command = "cd $frontend && npm run typecheck"
            Source  = "frontend package.json 'typecheck' (used by phase-12 workpiece gates)"
        },
        [pscustomobject]@{
            Name    = "governance"
            Command = "dotnet run --project $(Join-Path $script:AppRoot 'tools\governance-analyzer') -- --root $(Join-Path $script:AppRoot 'src') --fail-on-violation"
            Source  = "orchestrator_gates in phase-08..15"
        },
        [pscustomobject]@{
            Name    = "traceability"
            Command = "python $(Join-Path $script:RepoRoot 'audit-work\register\check_traceability.py')"
            Source  = "register tooling (phase after_each_wave)"
        },
        [pscustomobject]@{
            Name    = "buildplan"
            Command = "python $(Join-Path $script:RepoRoot 'audit-work\register\check_buildplan.py')"
            Source  = "register tooling (phase after_each_wave)"
        }
    )
    if ($IncludeDotnetTests) {
        $defs += [pscustomobject]@{
            Name    = "dotnet-tests"
            Command = "dotnet test $(Join-Path $script:AppRoot 'CrawlForge.sln')"
            Source  = "phase full gate (opt-in: ~50 min, see header)"
        }
    }
    if ($IncludeFrontendTests) {
        $defs += [pscustomobject]@{
            Name    = "frontend-tests"
            Command = "cd $frontend && npm run test"
            Source  = "frontend vitest workspace (opt-in: >5 min, see header)"
        }
    }
    $i = 0
    foreach ($d in $defs) {
        $i++
        $d | Add-Member -NotePropertyName Index -NotePropertyValue $i
    }
    return $defs
}

# --- repo mode: run the repo-wide gates ---------------------------------------

function Invoke-RepoMode {
    $gates = Get-RepoGates

    if ($ListOnly) {
        Write-GateLog "Repo gates: $($gates.Count) planned (nothing executed)."
        foreach ($g in $gates) {
            $wd = Get-CommandWorkdir $g.Command
            Write-GateLog ("  {0,2}. {1}  [{2}]  cwd={3}" -f $g.Index, $g.Name, $g.Source, $wd)
            Write-GateLog ("      {0}" -f $g.Command)
        }
        return 0
    }

    $results = @()
    $total = [System.Diagnostics.Stopwatch]::StartNew()
    foreach ($g in $gates) {
        $wd = Get-CommandWorkdir $g.Command
        $logFile = Join-Path $logDir ("{0:D2}-{1}.log" -f $g.Index, $g.Name)
        Write-GateLog ("#{0} {1} RUN (cwd={2}): {3}" -f $g.Index, $g.Name, $wd, $g.Command)
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        Push-Location $wd
        try {
            # Same execution model as run-phase-gates.ps1: each command string
            # runs in a child pwsh, from its phase-gate working directory.
            & pwsh -NoProfile -Command $g.Command 2>&1 | Tee-Object -FilePath $logFile | Out-Host
            $code = $LASTEXITCODE
        } catch {
            Add-Content -LiteralPath $logFile -Value ($_ | Out-String) -Encoding utf8
            $code = 1
        } finally { Pop-Location }
        $sw.Stop()
        if (-not (Test-Path -LiteralPath $logFile)) { New-Item -ItemType File -Path $logFile -Force | Out-Null }
        $results += [pscustomobject]@{
            Index   = $g.Index
            Name    = $g.Name
            Exit    = $code
            Seconds = [int]$sw.Elapsed.TotalSeconds
            Log     = $logFile
        }
        $verdict = if ($code -eq 0) { "OK" } else { "FAILED" }
        Write-GateLog ("#{0} {1} {2} exit={3} ({4}s)" -f $g.Index, $g.Name, $verdict, $code, [int]$sw.Elapsed.TotalSeconds)
        # check_traceability.py CRLF side effect (identical handling to run-phase-gates).
        if ($g.Command -match 'check_traceability\.py') { Restore-TraceabilityFile }
    }
    $total.Stop()

    Write-GateLog ("Summary ({0}s total):" -f [int]$total.Elapsed.TotalSeconds)
    foreach ($r in $results) {
        $verdict = if ($r.Exit -eq 0) { "PASS" } else { "FAIL" }
        Write-GateLog ("  {0} {1} ({2}s) log: {3}" -f $verdict, $r.Name, $r.Seconds, (Get-RelPath $r.Log))
    }
    $failed = @($results | Where-Object { $_.Exit -ne 0 })
    if ($failed.Count -gt 0) {
        Write-GateLog ("REPO GATES: FAIL - {0}/{1} gates failed ({2}) - logs: {3}" -f $failed.Count, $results.Count, (($failed | ForEach-Object { $_.Name }) -join ", "), $logDir)
        return 1
    }
    Write-GateLog ("REPO GATES: PASS - all {0} gates exit 0" -f $results.Count)
    return 0
}

# --- phase mode: delegate to the existing phase gate machinery ----------------

function Invoke-PhaseMode {
    if (-not (Test-Path -LiteralPath $script:PhaseGateScript)) {
        Fail-Usage "run-phase-gates.ps1 not found at $script:PhaseGateScript"
    }
    $childArgs = @("-NoProfile", "-File", $script:PhaseGateScript, "-Phase", $Phase)
    if ($ListOnly) { $childArgs += "-ListOnly" }
    $logFile = Join-Path $logDir ("phase-{0}.log" -f $Phase)

    Write-GateLog ("Delegating to the existing phase gate machinery: pwsh {0}" -f ($childArgs -join " "))
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    & pwsh @childArgs 2>&1 | Tee-Object -FilePath $logFile | Out-Host
    $code = $LASTEXITCODE
    $sw.Stop()
    if (-not (Test-Path -LiteralPath $logFile)) { New-Item -ItemType File -Path $logFile -Force | Out-Null }

    # run-phase-gates prints its own log directory; surface it when present.
    $childLogDir = $null
    $match = Select-String -LiteralPath $logFile -Pattern 'Logs: (.+)$' | Select-Object -Last 1
    if ($match) { $childLogDir = $match.Matches[0].Groups[1].Value.Trim() }
    $logShown = if ($childLogDir) { Get-RelPath $childLogDir } else { Get-RelPath $logFile }

    $verdict = if ($code -eq 0) { "PASS" } else { "FAIL" }
    Write-GateLog ("Summary ({0}s total):" -f [int]$sw.Elapsed.TotalSeconds)
    Write-GateLog ("  {0} phase-gates:{1} log: {2}" -f $verdict, $Phase, $logShown)
    if ($code -ne 0) {
        Write-GateLog ("PHASE GATES: FAIL - run-phase-gates.ps1 -Phase {0} exited {1}" -f $Phase, $code)
        return 1
    }
    Write-GateLog ("PHASE GATES: PASS - run-phase-gates.ps1 -Phase {0} exited 0" -f $Phase)
    return 0
}

# --- main --------------------------------------------------------------------

if ($Mode -eq "phase") {
    if (-not $Phase) { Fail-Usage "-Mode phase requires -Phase <id> (e.g. -Phase phase-12)." }
} elseif ($Phase) {
    Fail-Usage "-Phase is only valid with -Mode phase (got -Mode repo -Phase $Phase)."
}
Assert-PythonYaml

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$logDir = Join-Path $script:GateRoot ("logs\run-gates-{0}-{1}" -f $Mode, $stamp)
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$script:SummaryPath = Join-Path $logDir "summary.txt"

Write-GateLog ("CrawlForge gates: -Mode {0}{1} - canonical surface (CF_AGENT_ID {2})" -f `
        $Mode, $(if ($Phase -and $Mode -eq "phase") { " -Phase $Phase" } else { "" }), $(if ($script:SavedAgentId) { "cleared for this run" } else { "unset" }))
Write-GateLog "Logs: $logDir"

$exitCode = if ($Mode -eq "phase") { Invoke-PhaseMode } else { Invoke-RepoMode }
Exit-Gates $exitCode
