#!/bin/sh
# Edgegap injects ARBITRIUM_PORT_GAMEPORT_INTERNAL for the port named gameport.
# The server reads PORT and MAX_PLAYERS. Do not print the environment: a deployment can put a token in it.
set -eu

if [ -n "${ARBITRIUM_PORT_GAMEPORT_INTERNAL:-}" ]; then
  PORT="$ARBITRIUM_PORT_GAMEPORT_INTERNAL"
elif [ -z "${PORT:-}" ]; then
  PORT=7777
fi

if [ -z "${MAX_PLAYERS:-}" ]; then
  MAX_PLAYERS=8
fi

export PORT MAX_PLAYERS
echo "Street Empire server port ${PORT} max players ${MAX_PLAYERS}"

bin=$(find /server -type f -name "*.x86_64" | head -n 1)
if [ -z "$bin" ]; then
  echo "No server binary in /server"
  exit 1
fi

exec "$bin" -batchmode -nographics -server
