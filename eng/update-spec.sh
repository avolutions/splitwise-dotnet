#!/usr/bin/env bash
# Updates the Splitwise OpenAPI spec. Arguments are passed on, e.g. ./eng/update-spec.sh --ref main
set -euo pipefail
dotnet run "$(dirname "$0")/update-spec.cs" -- "$@"
