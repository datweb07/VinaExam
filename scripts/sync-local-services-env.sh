#!/usr/bin/env bash
# Copies ONLY whitelisted service keys from .env-production-backend to .env.services.local (git-ignored).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
{
  tr -d '\r' < "$root/.env-production-backend" | grep -E '^(Storage__Provider|Storage__Cloudinary[A-Za-z]+|Ai__[A-Za-z0-9_]+|Google__(Enabled|ClientId|ClientSecret))=' | grep -v '^Storage__CloudinaryRootFolder='
  echo 'Storage__CloudinaryRootFolder=vinaexam-dev'
} > "$root/.env.services.local"
echo "Wrote keys:"; sed -E 's/=.*//' "$root/.env.services.local"
