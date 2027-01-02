#!/usr/bin/env bash
# Boots the real API (Production settings) on an empty database, then calls it. CI only; all secrets are throw-away.
set -euo pipefail
: "${SQL_PASSWORD:?}"
cd "$(dirname "$0")/../../backend/ZAYNA.API/bin/Release/net8.0"

secret() { openssl rand -hex 32; }
export ASPNETCORE_ENVIRONMENT=Production
export ASPNETCORE_URLS=http://127.0.0.1:5080
export ConnectionStrings__DefaultConnection="Server=localhost,1433;Database=zayna_smoke;User Id=sa;Password=${SQL_PASSWORD};TrustServerCertificate=True"
export JwtSettings__SecretKey="$(secret)"
export Cors__AllowedOrigins__0=https://smoke.invalid
export WhatsApp__AppId=1
export WhatsApp__AppSecret="$(secret)"
export WhatsApp__EmbeddedSignupConfigId=2
export WhatsApp__VerifyToken="$(secret)"
export WhatsApp__TokenEncryptionKey="$(openssl rand -base64 32)"
export Ai__ApiKey=not-a-real-key
export Ai__Model=not-a-real-model

dotnet ZAYNA.API.dll --migrate
dotnet ZAYNA.API.dll > /tmp/api.log 2>&1 &
pid=$!
trap 'kill $pid 2>/dev/null || true' EXIT

base=http://127.0.0.1:5080
for _ in $(seq 1 60); do curl -fsS "$base/health/ready" >/dev/null 2>&1 && break; sleep 1; done

fail() { echo "::error title=Smoke test::$1"; tail -50 /tmp/api.log; exit 1; }
status() { curl -sS -o /tmp/body -w '%{http_code}' "$@"; }
expect() { local want=$1 what=$2; shift 2; local got; got=$(status "$@"); [ "$got" = "$want" ] || fail "$what: expected $want, got $got"; echo "ok: $what"; }

hook="$base/api/webhooks/whatsapp"
expect 200 "database ready" "$base/health/ready"
expect 200 "WhatsApp worker healthy" "$base/health/whatsapp"
expect 200 "webhook handshake" "$hook?hub.mode=subscribe&hub.verify_token=$WhatsApp__VerifyToken&hub.challenge=42"
[ "$(cat /tmp/body)" = 42 ] || fail "handshake did not echo the challenge"
expect 403 "wrong verify token refused" "$hook?hub.mode=subscribe&hub.verify_token=wrong&hub.challenge=42"

body='{"object":"whatsapp_business_account","entry":[{"changes":[{"field":"messages","value":{"metadata":{"phone_number_id":"1"},"messages":[{"id":"wamid.smoke","from":"96890000000","type":"text","text":{"body":"smoke-message"}}]}}]}]}'
signature="sha256=$(printf '%s' "$body" | openssl dgst -sha256 -hmac "$WhatsApp__AppSecret" | awk '{print $NF}')"
expect 401 "unsigned webhook refused" -H 'Content-Type: application/json' --data-binary "$body" "$hook"
expect 200 "signed webhook accepted" -H 'Content-Type: application/json' -H "X-Hub-Signature-256: $signature" --data-binary "$body" "$hook"
expect 401 "owner API needs sign-in" "$base/api/owner/whatsapp"

sleep 5 # let the background worker cycle
kill -0 $pid || fail "API stopped"
for value in "$WhatsApp__AppSecret" "$WhatsApp__VerifyToken" "$WhatsApp__TokenEncryptionKey" smoke-message 96890000000; do
  if grep -qF -- "$value" /tmp/api.log; then fail "a secret or message content appeared in the log"; fi
done
if grep -qE 'WhatsApp (configuration|worker cycle failed|token key rotation failed)|Webhook storage failed|"LogLevel":"Critical"' /tmp/api.log; then fail "errors in the log"; fi
echo "::notice title=Smoke test::API started on an empty database; health, webhook and auth checks passed."
