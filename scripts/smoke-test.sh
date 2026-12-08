#!/bin/bash
# Smoke test E2E contra la API local (proveedor InMemory) — verifica el flujo completo con curl.
# Uso: bash /home/z/my-project/scripts/smoke-test.sh
set -e
BASE=${BASE:-http://127.0.0.1:5085}

echo "== 1. Health =="
curl -s $BASE/health

echo; echo "== 2. Version =="
curl -s $BASE/api/v1/system/version

echo; echo "== 3. Login admin =="
LOGIN=$(curl -s -X POST $BASE/api/v1/auth/login -H "Content-Type: application/json" \
  -d '{"email":"smoke@jobtracker.local","password":"Smoke-Test-2026x"}')
echo "$LOGIN" | head -c 200; echo
TOKEN=$(echo "$LOGIN" | python3 -c "import sys,json;print(json.load(sys.stdin)['accessToken'])")
AUTH="Authorization: Bearer $TOKEN"

echo "== 4. Crear agente =="
AGENT=$(curl -s -X POST $BASE/api/v1/agents -H "$AUTH" -H "Content-Type: application/json" \
  -d '{"name":"AgenteSmoke","provider":"Ejemplo","description":"Agente de humo"}')
echo "$AGENT"
AGENT_ID=$(echo "$AGENT" | python3 -c "import sys,json;print(json.load(sys.stdin)['id'])")

echo "== 5. Crear API Key =="
KEY=$(curl -s -X POST $BASE/api/v1/agents/$AGENT_ID/api-keys -H "$AUTH" -H "Content-Type: application/json" \
  -d '{"name":"SmokeKey","permissions":["SubmitOffers","SubmitBatch","CheckDuplicates","ManageExecutions"]}')
RAWKEY=$(echo "$KEY" | python3 -c "import sys,json;print(json.load(sys.stdin)['rawKey'])")
echo "rawKey prefix: ${RAWKEY:0:12}..."

echo "== 6. Lote de ofertas vía X-API-Key =="
BATCH=$(curl -s -X POST $BASE/api/v1/job-offers/batch \
  -H "Content-Type: application/json" -H "X-API-Key: $RAWKEY" -H "Idempotency-Key: smoke-$(date +%s)-$$" \
  -d '{
    "externalExecutionId":"exec-smoke-1",
    "startedAt":"2026-12-08T10:00:00Z",
    "finishedAt":"2026-12-08T10:05:00Z",
    "executionStatus":"Completed",
    "offersFound":2,
    "portalsConsulted":["LinkedIn","Indeed"],
    "errors":[],
    "offers":[
      {"externalId":"smoke-1","title":"Backend .NET","company":"Acme","description":"Dev .NET","seniority":"Senior",
       "technologies":["C#",".NET"],"country":"Argentina","location":"Buenos Aires","workMode":"Remote",
       "employmentType":"FullTime","portal":"LinkedIn","originalUrl":"https://www.linkedin.com/jobs/view/smoke1",
       "verificationStatus":"PendingVerification"},
      {"externalId":"smoke-2","title":"Fullstack React","company":"Globex","technologies":["React","TypeScript"],
       "workMode":"Hybrid","portal":"Indeed","originalUrl":"https://indeed.example/job/smoke2","salaryMinimum":1000,
       "salaryMaximum":2000,"salaryCurrency":"USD","compatibilityScore":85}
    ]}')
echo "$BATCH" | python3 -m json.tool | head -30

echo "== 7. Listar ofertas (JWT) =="
curl -s "$BASE/api/v1/job-offers?page=1&pageSize=5" -H "$AUTH" | python3 -m json.tool | head -25

echo "== 8. Dashboard summary =="
curl -s $BASE/api/v1/dashboard/summary -H "$AUTH"

echo; echo "== 9. Crear seguimiento + cambio de estado =="
OFFER_ID=$(echo "$BATCH" | python3 -c "import sys,json;print(json.load(sys.stdin)['items'][0]['jobOfferId'])")
APP=$(curl -s -X POST $BASE/api/v1/applications -H "$AUTH" -H "Content-Type: application/json" \
  -d "{\"jobOfferId\":\"$OFFER_ID\"}")
echo "$APP"
APP_ID=$(echo "$APP" | python3 -c "import sys,json;print(json.load(sys.stdin)['id'])")
curl -s -X PATCH $BASE/api/v1/applications/$APP_ID/status -H "$AUTH" -H "Content-Type: application/json" \
  -d '{"status":"Applied","notes":"Me postulé manualmente"}'
echo
curl -s $BASE/api/v1/applications/$APP_ID/history -H "$AUTH"

echo; echo "== 10. Check-duplicate =="
curl -s -X POST $BASE/api/v1/job-offers/check-duplicate -H "$AUTH" -H "Content-Type: application/json" \
  -d '{"title":"Backend .NET","company":"Acme","portal":"LinkedIn","originalUrl":"https://www.linkedin.com/jobs/view/smoke1?utm_source=x"}' | head -c 300

echo; echo "== 11. Export JSON =="
curl -s "$BASE/api/v1/export/json" -H "$AUTH" -o /tmp/export-smoke.json -w "export http=%{http_code} bytes=%{size_download}\n"

echo "== 12. Swagger disponible =="
curl -s -o /dev/null -w "swagger ui http=%{http_code}\n" $BASE/swagger/index.html
curl -s $BASE/swagger/v1/swagger.json -o /home/z/my-project/download/JobTrackerAI/docs/openapi.json -w "openapi.json bytes=%{size_download}\n"

echo "SMOKE OK"
