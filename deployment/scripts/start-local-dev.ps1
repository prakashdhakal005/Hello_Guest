$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$composeFile = Join-Path $repoRoot 'deployment\docker-compose.dev.yml'
$apiDir = Join-Path $repoRoot 'backend\HelloGuest.API'
$workerDir = Join-Path $repoRoot 'backend\HelloGuest.Worker'
$frontendDir = Join-Path $repoRoot 'frontend\hello-guest-dashboard'
$logDir = Join-Path $env:TEMP 'helloguest-local-dev'
New-Item -ItemType Directory -Path $logDir -Force | Out-Null

Write-Host 'Ensuring containerized API/Worker/Frontend dev containers are stopped...' -ForegroundColor Cyan
docker stop helloguest-api-dev helloguest-worker-dev helloguest-frontend-dev 2>$null | Out-Null
docker rm helloguest-api-dev helloguest-worker-dev helloguest-frontend-dev 2>$null | Out-Null

Write-Host 'Starting PostgreSQL & pgAdmin 4 via Docker Compose...' -ForegroundColor Cyan
docker compose -f $composeFile up -d --remove-orphans
if ($LASTEXITCODE -ne 0) {
    throw 'Failed to start postgres/pgadmin containers.'
}

Write-Host 'Waiting for PostgreSQL on 127.0.0.1:5432...' -ForegroundColor Cyan
$pgReady = $false
for ($i = 0; $i -lt 30; $i++) {
    $tcp = Test-NetConnection -ComputerName 127.0.0.1 -Port 5432 -WarningAction SilentlyContinue
    if ($tcp.TcpTestSucceeded) {
        $pgReady = $true
        break
    }
    Start-Sleep -Seconds 1
}
if (-not $pgReady) {
    throw 'PostgreSQL did not become reachable on 127.0.0.1:5432.'
}

$procs = @()
try {
    $apiOut = Join-Path $logDir 'api.log'
    $workerOut = Join-Path $logDir 'worker.log'
    $webOut = Join-Path $logDir 'frontend.log'
    '' | Set-Content $apiOut, $workerOut, $webOut

    Write-Host 'Starting HelloGuest.API from local source (http://localhost:5000)...' -ForegroundColor Green
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = 'http://localhost:5000'
    $apiProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList 'run', '--project', $apiDir, '--no-launch-profile' `
        -WorkingDirectory $apiDir `
        -NoNewWindow -PassThru `
        -RedirectStandardOutput $apiOut -RedirectStandardError (Join-Path $logDir 'api.err.log')
    $procs += $apiProc

    Write-Host 'Waiting for API readiness (http://localhost:5000/health/ready)...' -ForegroundColor Cyan
    $apiReady = $false
    for ($i = 0; $i -lt 60; $i++) {
        if ($apiProc.HasExited) {
            break
        }
        try {
            $resp = Invoke-WebRequest -Uri 'http://localhost:5000/health/ready' -UseBasicParsing -TimeoutSec 2
            if ($resp.StatusCode -eq 200) {
                $apiReady = $true
                break
            }
        } catch {
            Start-Sleep -Seconds 1
        }
    }
    if (-not $apiReady) {
        Get-Content $apiOut -Tail 30
        Get-Content (Join-Path $logDir 'api.err.log') -Tail 30
        throw 'API failed to start or become ready on http://localhost:5000.'
    }

    Write-Host 'Starting HelloGuest.Worker from local source...' -ForegroundColor Green
    $env:DOTNET_ENVIRONMENT = 'Development'
    $workerProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList 'run', '--project', $workerDir, '--no-launch-profile' `
        -WorkingDirectory $workerDir `
        -NoNewWindow -PassThru `
        -RedirectStandardOutput $workerOut -RedirectStandardError (Join-Path $logDir 'worker.err.log')
    $procs += $workerProc

    Write-Host 'Starting Vite React dashboard from local source (http://localhost:5173)...' -ForegroundColor Green
    $webProc = Start-Process -FilePath 'npm.cmd' `
        -ArgumentList 'run', 'dev' `
        -WorkingDirectory $frontendDir `
        -NoNewWindow -PassThru `
        -RedirectStandardOutput $webOut -RedirectStandardError (Join-Path $logDir 'frontend.err.log')
    $procs += $webProc

    Write-Host ''
    Write-Host 'Local dev stack running (Ctrl+C to stop API, Worker, and Frontend):' -ForegroundColor Yellow
    Write-Host '  Frontend : http://localhost:5173'
    Write-Host '  API/Swag : http://localhost:5000/swagger'
    Write-Host '  Hangfire : http://localhost:5000/hangfire'
    Write-Host '  pgAdmin4 : http://localhost:5050'
    Write-Host "  Logs     : $logDir"
    Write-Host ''

    while (-not ($procs | Where-Object { $_.HasExited })) {
        Start-Sleep -Seconds 1
    }
    Write-Warning "One of the local dev processes exited; check logs in $logDir."
}
finally {
    Write-Host 'Stopping local API, Worker, and Frontend process trees...' -ForegroundColor Yellow
    foreach ($p in $procs) {
        if ($p -and -not $p.HasExited) {
            cmd /c "taskkill /T /F /PID $($p.Id)" 2>$null | Out-Null
        }
    }
}
