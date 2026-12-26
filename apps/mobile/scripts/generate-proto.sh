#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
# Restore the backend before generating the mobile client.
packages="$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')"
tools="${packages%/}/grpc.tools/2.85.0"
transcoding="${packages%/}/microsoft.aspnetcore.grpc.jsontranscoding/11.0.1/content/protos"
case "$(uname -s)-$(uname -m)" in
  Darwin-*) platform=macosx_universal ;;
  Linux-x86_64) platform=linux_x64 ;;
  Linux-aarch64) platform=linux_arm64 ;;
  *) echo 'Install protoc and run generation manually for this platform.' >&2; exit 1 ;;
esac
mkdir -p src/generated
"$tools/tools/$platform/protoc" \
  -I ../backend/Protos -I "$transcoding" -I "$tools/build/native/include" \
  --plugin=protoc-gen-es=./node_modules/.bin/protoc-gen-es \
  --es_out=src/generated --es_opt=target=ts \
  ../backend/Protos/orders.proto "$transcoding/google/api/annotations.proto" "$transcoding/google/api/http.proto"
