#!/usr/bin/env bash
# 실행 중인 앱(기본 http://localhost:8080)에 대한 스모크 테스트.
# 헬스 체크가 Healthy가 될 때까지 기다린 뒤, 화면 경로와 API 404, 화면 스크립트 파일을 확인한다.
set -euo pipefail

BASE_URL="${1:-http://localhost:8080}"
fail() { echo "실패: $*" >&2; exit 1; }

echo "헬스 체크 대기: $BASE_URL/health"
for i in $(seq 1 60); do
  if [ "$(curl -fsS "$BASE_URL/health" 2>/dev/null || true)" = "Healthy" ]; then
    echo "  Healthy (${i}번째 시도)"
    break
  fi
  [ "$i" -eq 60 ] && fail "/health가 2분 안에 Healthy가 되지 않았습니다."
  sleep 2
done

check_html() {
  local path="$1" body ctype
  ctype=$(curl -fsS -o /tmp/smoke-body -w '%{content_type}' "$BASE_URL$path") || fail "$path 요청 실패"
  [[ "$ctype" == text/html* ]] || fail "$path 의 Content-Type이 HTML이 아닙니다: $ctype"
  grep -q '<div id="app">' /tmp/smoke-body || fail "$path 응답에 Blazor 시작 요소가 없습니다."
  echo "  $path → 200 HTML"
}

check_html "/"
check_html "/admin/resources"

status=$(curl -s -o /dev/null -w '%{http_code}' "$BASE_URL/api/does-not-exist")
[ "$status" = "404" ] || fail "/api/does-not-exist 가 404가 아니라 $status 입니다."
echo "  /api/does-not-exist → 404"

status=$(curl -s -o /dev/null -w '%{http_code}' "$BASE_URL/api/resources")
[ "$status" = "401" ] || fail "로그인 없이 /api/resources 가 401이 아니라 $status 입니다."
echo "  /api/resources (로그인 없음) → 401"

# index.html이 가리키는 Blazor 시작 스크립트를 실제로 내려받을 수 있는지 확인한다.
script=$(grep -o '_framework/blazor\.webassembly[^"]*\.js' /tmp/smoke-body | head -1)
[ -n "$script" ] || fail "index.html에서 Blazor 스크립트 경로를 찾지 못했습니다."
status=$(curl -s -o /dev/null -w '%{http_code}' "$BASE_URL/$script")
[ "$status" = "200" ] || fail "/$script 가 200이 아니라 $status 입니다."
echo "  /$script → 200"

echo "스모크 테스트 통과"
