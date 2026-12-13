#!/usr/bin/env bash
# Push the Linux dedicated server image and create or update the Edgegap app "street-empire".
# Reads EDGEGAP_API_TOKEN from the environment only. Never prints that value, the registry token,
# or an API response body (a version response repeats the registry token).
# Exits 0 with a notice when EDGEGAP_API_TOKEN or the registry secrets are missing.
set -euo pipefail

APP="street-empire"
API="https://api.edgegap.com"
REGISTRY="registry.edgegap.com"
ICON="iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="

notice() {
  echo "::notice title=Edgegap skipped::$1"
  echo "$1"
}

if [ -z "${EDGEGAP_API_TOKEN:-}" ]; then
  notice "EDGEGAP_API_TOKEN is not set. Skipping the image push and the Edgegap application update."
  exit 0
fi

missing=()
[ -z "${EDGEGAP_REGISTRY_USERNAME:-}" ] && missing+=("EDGEGAP_REGISTRY_USERNAME")
[ -z "${EDGEGAP_REGISTRY_TOKEN:-}" ] && missing+=("EDGEGAP_REGISTRY_TOKEN")
[ -z "${EDGEGAP_REGISTRY_PROJECT:-}" ] && missing+=("EDGEGAP_REGISTRY_PROJECT")
if [ "${#missing[@]}" -gt 0 ]; then
  joined=$(printf '%s, ' "${missing[@]}")
  joined=${joined%, }
  notice "EDGEGAP_API_TOKEN is set, but registry secrets are missing: ${joined}. Skipping the image push. Copy them from the Edgegap Container Registry page."
  exit 0
fi

sanitize_version() {
  local raw="$1"
  raw="${raw#refs/tags/}"
  case "$raw" in
    v[0-9]*) raw="${raw#v}" ;;
    V[0-9]*) raw="${raw#V}" ;;
  esac
  raw=$(printf '%s' "$raw" | tr -c 'A-Za-z0-9._-' '-' | tr -d '\n' | cut -c1-64)
  if [ "$raw" = "latest" ] || [ "$raw" = "LATEST" ]; then
    raw="not-latest"
  fi
  if [ -z "$raw" ]; then
    raw="untagged"
  fi
  printf '%s' "$raw"
}

raw_version="${EDGEGAP_VERSION:-}"
if [ -z "$raw_version" ]; then
  if [ "${GITHUB_REF_TYPE:-}" = "tag" ]; then
    raw_version="${GITHUB_REF_NAME:-untagged}"
  else
    short="${GITHUB_SHA:-local}"
    raw_version="sha-${short:0:7}"
  fi
fi
version=$(sanitize_version "$raw_version")
project="${EDGEGAP_REGISTRY_PROJECT%/}"
image="${REGISTRY}/${project}/${APP}:${version}"
namespaced="${project}/${APP}"

if [ ! -d build/StandaloneLinux64 ]; then
  echo "Linux server output is missing at build/StandaloneLinux64. Run the Build Linux Server job first."
  exit 1
fi

echo "Push ${APP} version ${version}"

umask 077
ctx=$(mktemp -d)
body=$(mktemp)
curl_config=$(mktemp)
trap 'rm -rf "$ctx" "$body" "${body}.request" "$curl_config"' EXIT
{
  printf 'header = "Authorization: token %s"\n' "$EDGEGAP_API_TOKEN"
  printf 'header = "Accept: application/json"\n'
  printf 'silent\n'
  printf 'show-error\n'
} > "$curl_config"

mkdir -p "$ctx/build/StandaloneLinux64" "$ctx/server"
cp -a build/StandaloneLinux64/. "$ctx/build/StandaloneLinux64/"
cp server/Dockerfile server/entrypoint.sh "$ctx/server/"

printf '%s' "$EDGEGAP_REGISTRY_TOKEN" | docker login "$REGISTRY" --username "$EDGEGAP_REGISTRY_USERNAME" --password-stdin >/dev/null
docker build --platform linux/amd64 -f "$ctx/server/Dockerfile" -t "$image" "$ctx"
docker push "$image"
docker logout "$REGISTRY" >/dev/null || true

# Status code only. The response file is deleted and never printed.
edgegap() {
  local method="$1" path="$2"
  local code
  if [ "$method" = "GET" ]; then
    code=$(curl --config "$curl_config" -o "$body" -w "%{http_code}" -X GET "${API}${path}")
  else
    code=$(curl --config "$curl_config" -o "$body" -w "%{http_code}" -X "$method" \
      -H "Content-Type: application/json" \
      --data-binary @"${body}.request" \
      "${API}${path}")
  fi
  printf '%s' "$code"
}

fail() {
  local code="$1"
  local message
  message=$(jq -r 'if type == "object" then (.message // .error // "request failed") else "request failed" end' "$body" 2>/dev/null || true)
  if [ -z "$message" ] || [ "$message" = "null" ]; then
    message="request failed"
  fi
  echo "Edgegap HTTP ${code}: ${message}"
  exit 1
}

code=$(edgegap GET "/v1/app/${APP}")
if [ "$code" = "404" ]; then
  jq -n --arg name "$APP" --arg image "$ICON" '{name:$name, is_active:true, image:$image}' > "$body.request"
  code=$(edgegap POST "/v1/app")
  if [ "$code" != "200" ] && [ "$code" != "201" ]; then
    fail "$code"
  fi
elif [ "$code" != "200" ]; then
  fail "$code"
fi

write_version() {
  jq -n \
    --arg name "$version" \
    --arg repo "$REGISTRY" \
    --arg image "$namespaced" \
    --arg tag "$version" \
    --arg user "$EDGEGAP_REGISTRY_USERNAME" \
    --arg token "$EDGEGAP_REGISTRY_TOKEN" \
    '{
      name:$name,
      is_active:true,
      req_cpu:1536,
      req_memory:3072,
      req_video:0,
      max_duration:60,
      time_to_deploy:180,
      verify_image:true,
      restart_policy:"on_failure",
      docker_repository:$repo,
      docker_image:$image,
      docker_tag:$tag,
      private_username:$user,
      private_token:$token,
      ports:[{port:7777, protocol:"UDP", to_check:false, name:"gameport"}],
      envs:[{key:"MAX_PLAYERS", value:"8", is_hidden:false}]
    }' > "$body.request"
}

code=$(edgegap GET "/v1/app/${APP}/version/${version}")
if [ "$code" = "404" ]; then
  write_version
  code=$(edgegap POST "/v1/app/${APP}/version")
  if [ "$code" != "200" ] && [ "$code" != "201" ]; then
    fail "$code"
  fi
elif [ "$code" = "200" ]; then
  write_version
  code=$(edgegap PATCH "/v1/app/${APP}/version/${version}")
  if [ "$code" != "200" ]; then
    fail "$code"
  fi
else
  fail "$code"
fi

echo "Edgegap application ${APP} version ${version} is updated."
