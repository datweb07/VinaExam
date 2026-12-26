#!/usr/bin/env bash
# Fails when an env file that local tooling loads points at production or holds a forbidden key.
# Never prints values. `.env-production-*` files are reference copies no tool loads: reported, not scanned.
set -u
root="$(cd "$(dirname "$0")/.." && pwd)"
forbidden_hosts='neon\.tech|supabase|onrender\.com'
forbidden_keys='^(export[[:space:]]+)?(ConnectionStrings__[A-Za-z0-9_]+|DB_CONNECTION_STRING|MIGRATION_DB_CONNECTION_STRING|Database__[A-Za-z0-9_]+|DATABASE_URL|Jwt__SecretKey|Billing__SePayApiKey|PlatformBilling__SePayApiKey|Observability__DiagnosticsApiKey)[[:space:]]*=[[:space:]]*[^[:space:]]'
failed=0
fail() { echo "FAIL  $1"; failed=1; }

shopt -s nullglob dotglob
for file in "$root"/.env "$root"/.env.* "$root"/web/.env "$root"/web/.env.*; do
  [ -f "$file" ] || continue
  name="${file#"$root"/}"
  case "$name" in *.example) continue ;; esac
  content="$(tr -d '\r' < "$file" | grep -vE '^[[:space:]]*#')"
  echo "$content" | grep -qiE "$forbidden_hosts" && fail "$name contains a production host (neon.tech / supabase / onrender.com)"
  while IFS= read -r key; do
    [ -n "$key" ] && fail "$name defines forbidden key $key"
  done < <(echo "$content" | grep -E "$forbidden_keys" | sed -E 's/^export[[:space:]]+//; s/[[:space:]]*=.*//')
  api="$(echo "$content" | grep -E '^VITE_API_BASE_URL[[:space:]]*=' | tail -1 | sed -E 's/^[^=]*=[[:space:]]*//; s/["'"'"']//g')"
  [ -n "$api" ] && [ "$api" != "/api/v1" ] && fail "$name must set VITE_API_BASE_URL=/api/v1"
  echo "$content" | grep -qE '^VITE_WEB3FORMS_ACCESS_KEY[[:space:]]*=[[:space:]]*[^[:space:]]' && fail "$name defines forbidden key VITE_WEB3FORMS_ACCESS_KEY"
  echo "scanned $name"
done
for file in "$root"/.env-production* "$root"/web/.env-production*; do
  echo "note  ${file#"$root"/} is a production reference copy; never load it locally"
done
# Compose and Vite both let the shell override env files.
for key in VITE_API_BASE_URL ConnectionStrings__Database DATABASE_URL; do
  value="${!key-}"
  [ -n "$value" ] && echo "$value" | grep -qiE "$forbidden_hosts" && fail "shell variable $key points at production"
done
[ "$failed" -eq 0 ] && echo "OK    local environment is safe"
exit "$failed"
