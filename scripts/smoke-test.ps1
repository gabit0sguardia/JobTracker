# Smoke test E2E contra la API local o desplegada (proveedor InMemory o SQL Server).
# Verifica el flujo completo con PowerShell 5.1+ / PowerShell 7:
#   pwsh ./scripts/smoke-test.ps1 -BaseUrl http://127.0.0.1:5085
# Requisitos previos (servidor local de prueba):
#   $env:Admin__Email="smoke@jobtracker.local"; $env:Admin__InitialPassword="Smoke-Test-2026x"
#   $env:ASPNETCORE_URLS="http://127.0.0.1:5085"; $env:Database__Provider="InMemory"
#   $env:Database__Name="smoke-ps"; $env:Jwt__SigningKey="smoke-test-signing-key-0123456789abcdef-0123456789abcdef"
param(
    [string]$BaseUrl = $env:SMOKE_BASE_URL,
    [string]$AdminEmail = "smoke@jobtracker.local",
    [string]$AdminPassword = "Smoke-Test-2026x"
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($BaseUrl)) { $BaseUrl = "http://127.0.0.1:5085" }
$BaseUrl = $BaseUrl.TrimEnd('/')

function Step($n, $title) { Write-Host "`n== $n. $title ==" -ForegroundColor Cyan }

Step 1 "Health"
$health = Invoke-RestMethod -Uri "$BaseUrl/health" -Method Get
Write-Host ($health | ConvertTo-Json -Compress -Depth 4)

Step 2 "Version"
Invoke-RestMethod -Uri "$BaseUrl/api/v1/system/version" -Method Get | ConvertTo-Json -Compress

Step 3 "Login admin"
$loginBody = @{ email = $AdminEmail; password = $AdminPassword } | ConvertTo-Json
$login = Invoke-RestMethod -Uri "$BaseUrl/api/v1/auth/login" -Method Post -ContentType "application/json" -Body $loginBody
$token = $login.accessToken
Write-Host "accessToken recibido (primeros 20 chars): $($token.Substring(0, [Math]::Min(20, $token.Length)))..."
$headers = @{ Authorization = "Bearer $token" }

Step 4 "Crear agente"
$agentBody = @{ name = "AgenteSmokePS"; provider = "Ejemplo"; description = "Agente de humo (PowerShell)" } | ConvertTo-Json
$agent = Invoke-RestMethod -Uri "$BaseUrl/api/v1/agents" -Method Post -ContentType "application/json" -Headers $headers -Body $agentBody
$agentId = $agent.id
Write-Host "agente id: $agentId"

Step 5 "Crear API Key"
$keyBody = @{ name = "SmokeKeyPS"; permissions = @("SubmitOffers", "SubmitBatch", "CheckDuplicates", "ManageExecutions") } | ConvertTo-Json
$key = Invoke-RestMethod -Uri "$BaseUrl/api/v1/agents/$agentId/api-keys" -Method Post -ContentType "application/json" -Headers $headers -Body $keyBody
$rawKey = $key.rawKey
Write-Host "rawKey prefix: $($rawKey.Substring(0, 12))..."

Step 6 "Lote de ofertas via X-API-Key"
$batchBody = @{
    externalExecutionId = "exec-smoke-ps-1"
    startedAt           = "2026-12-08T10:00:00Z"
    finishedAt          = "2026-12-08T10:05:00Z"
    executionStatus     = "Completed"
    offersFound         = 2
    portalsConsulted    = @("LinkedIn", "Indeed")
    errors              = @()
    offers              = @(
        @{
            externalId = "smoke-ps-1"; title = "Backend .NET"; company = "Acme"; description = "Dev .NET"
            seniority = "Senior"; technologies = @("C#", ".NET"); country = "Argentina"
            location = "Buenos Aires"; workMode = "Remote"; employmentType = "FullTime"
            portal = "LinkedIn"; originalUrl = "https://www.linkedin.com/jobs/view/smoke-ps-1"
            verificationStatus = "PendingVerification"
        },
        @{
            externalId = "smoke-ps-2"; title = "Fullstack React"; company = "Globex"
            technologies = @("React", "TypeScript"); workMode = "Hybrid"
            portal = "Indeed"; originalUrl = "https://indeed.example/job/smoke-ps-2"
            salaryMinimum = 1000; salaryMaximum = 2000; salaryCurrency = "USD"; compatibilityScore = 85
        }
    )
} | ConvertTo-Json -Depth 6
$batchHeaders = @{ "X-API-Key" = $rawKey; "Idempotency-Key" = [guid]::NewGuid().ToString() }
$batch = Invoke-RestMethod -Uri "$BaseUrl/api/v1/job-offers/batch" -Method Post -ContentType "application/json" -Headers $batchHeaders -Body $batchBody
Write-Host ("created={0} updated={1} duplicates={2} rejected={3}" -f $batch.created, $batch.updated, $batch.duplicates, $batch.rejected)
if ($batch.created -ne 2) { throw "Se esperaban 2 ofertas creadas" }

Step 7 "Listar ofertas (JWT)"
$list = Invoke-RestMethod -Uri "$BaseUrl/api/v1/job-offers?page=1&pageSize=5" -Method Get -Headers $headers
Write-Host "totalCount: $($list.totalCount)"
if ($list.totalCount -lt 2) { throw "El listado no contiene las ofertas del lote" }

Step 8 "Dashboard summary"
$summary = Invoke-RestMethod -Uri "$BaseUrl/api/v1/dashboard/summary" -Method Get -Headers $headers
Write-Host ("totalOffers={0} offersToday={1} activeAgents={2}" -f $summary.totalOffers, $summary.offersToday, $summary.activeAgents)

Step 9 "Crear seguimiento + cambio de estado"
$offerId = $batch.items[0].jobOfferId
$appBody = @{ jobOfferId = $offerId } | ConvertTo-Json
$app = Invoke-RestMethod -Uri "$BaseUrl/api/v1/applications" -Method Post -ContentType "application/json" -Headers $headers -Body $appBody
$statusBody = @{ status = "applied"; notes = "Me postulé manualmente" } | ConvertTo-Json
Invoke-RestMethod -Uri "$BaseUrl/api/v1/applications/$($app.id)/status" -Method Patch -ContentType "application/json" -Headers $headers -Body $statusBody | Out-Null
$history = Invoke-RestMethod -Uri "$BaseUrl/api/v1/applications/$($app.id)/history" -Method Get -Headers $headers
Write-Host ("historial: {0} registros; ultimo estado={1}" -f $history.Count, $history[-1].newStatus)

Step 10 "Check-duplicate (misma URL con tracking params)"
$dupBody = @{ title = "Backend .NET"; company = "Acme"; portal = "LinkedIn"; originalUrl = "https://www.linkedin.com/jobs/view/smoke-ps-1?utm_source=x" } | ConvertTo-Json
$dup = Invoke-RestMethod -Uri "$BaseUrl/api/v1/job-offers/check-duplicate" -Method Post -ContentType "application/json" -Headers $headers -Body $dupBody
Write-Host "isConfirmedDuplicate: $($dup.isConfirmedDuplicate)"
if (-not $dup.isConfirmedDuplicate) { throw "No se detecto el duplicado confirmado" }

Step 11 "Export JSON"
$tmp = Join-Path $env:TEMP "export-smoke-ps.json"
Invoke-WebRequest -Uri "$BaseUrl/api/v1/export/json" -Headers $headers -OutFile $tmp | Out-Null
Write-Host ("export bytes: {0}" -f (Get-Item $tmp).Length)

Step 12 "Swagger disponible"
$swagger = Invoke-WebRequest -Uri "$BaseUrl/swagger/index.html" -Method Get -UseBasicParsing
Write-Host "swagger status: $($swagger.StatusCode)"
Invoke-WebRequest -Uri "$BaseUrl/swagger/v1/swagger.json" -OutFile (Join-Path (Get-Location) "openapi-smoke.json") | Out-Null

Write-Host "`nSMOKE OK (PowerShell)" -ForegroundColor Green
