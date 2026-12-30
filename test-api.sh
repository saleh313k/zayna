#!/usr/bin/env bash
# =============================================================================
# test-api.sh - smoke test of a RUNNING ZAYNA API (read-only)
#
# It only reads: it never sends an email or SMS and never creates or changes data, so it is safe to run against production.
# Usage:  ./test-api.sh [BASE_URL]        default http://localhost:5000        production: https://your-domain
# Exit code 0 = every check passed.
# =============================================================================
set -u
BASE="${1:-http://localhost:5000}"
BASE="${BASE%/}"
failures=0

# fetch NAME URL EXPECTED_HTTP_STATUS [TEXT_THAT_MUST_APPEAR_IN_THE_BODY]
fetch() {
  local name="$1" url="$2" want="$3" needle="${4:-}" out code body
  if ! out="$(curl -sS -m 15 -w '\n%{http_code}' "$url" 2>&1)"; then
    echo "FAIL  $name - cannot connect to $url"; failures=$((failures + 1)); return
  fi
  code="${out##*$'\n'}"
  body="${out%$'\n'*}"
  if [ "$code" != "$want" ]; then
    echo "FAIL  $name - HTTP $code (expected $want)"; failures=$((failures + 1)); return
  fi
  if [ -n "$needle" ] && ! printf '%s' "$body" | grep -q -- "$needle"; then
    echo "FAIL  $name - the response does not contain: $needle"; failures=$((failures + 1)); return
  fi
  echo "ok    $name"
}

echo "ZAYNA API smoke test: $BASE"
fetch "liveness  /health/live"                        "$BASE/health/live"          200
fetch "readiness /health/ready (database reachable)"  "$BASE/health/ready"         200
fetch "public salon list /api/catalog/salons"         "$BASE/api/catalog/salons"   200 '"success":true'
fetch "profile needs a sign-in (401 without token)"   "$BASE/api/customer/me"      401
fetch "admin area needs a sign-in (401 without token)" "$BASE/api/admin/reviews"   401
fetch "notifications need a sign-in (401 without token)" "$BASE/api/notifications" 401

case "$BASE" in
  http://localhost*|http://127.0.0.1*) ;;   # Swagger is expected in local development only
  *) fetch "Swagger is NOT exposed" "$BASE/swagger/index.html" 404 ;;
esac

echo
if [ "$failures" -eq 0 ]; then
  echo "All checks passed."
else
  echo "$failures check(s) FAILED."
  exit 1
fi
