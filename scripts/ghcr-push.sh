#!/usr/bin/env bash
# Push one already built and verified image, retrying only the push.
#
# GHCR can answer a `docker push` with "unknown blob": the manifest names a
# layer whose upload the registry lost (0.4.27 and 0.4.28, three times in a
# row, each time a different layer that `docker push` never reported). A new
# push re-checks every layer, uploads only what the registry is missing and
# writes the same manifest, so repeating it is safe. The image is never
# rebuilt here: its bytes, and therefore its digest, stay the verified ones.
set -euo pipefail

image="${1:?usage: scripts/ghcr-push.sh IMAGE}"
attempts="${GHCR_PUSH_ATTEMPTS:-4}"
delay="${GHCR_PUSH_DELAY_SECONDS:-15}"

for ((attempt = 1; ; attempt++)); do
  if docker push "$image"; then
    exit 0
  fi
  if ((attempt >= attempts)); then
    echo "docker push $image failed $attempts times" >&2
    exit 1
  fi
  echo "docker push $image failed (attempt $attempt of $attempts); retrying in $((delay * attempt))s" >&2
  sleep $((delay * attempt))
done
