#!/usr/bin/env bash
set -euo pipefail

destination="${1:?Usage: install-grpcurl.sh <destination>}"
version=1.9.4
case "$(uname -s)-$(uname -m)" in
  Linux-x86_64) platform=linux_x86_64 ;;
  Linux-aarch64) platform=linux_arm64 ;;
  Darwin-arm64) platform=osx_arm64 ;;
  Darwin-x86_64) platform=osx_x86_64 ;;
  *) echo 'Unsupported grpcurl platform' >&2; exit 1 ;;
esac

mkdir -p "$destination"
cd "$destination"
archive="grpcurl_${version}_${platform}.tar.gz"
checksums="grpcurl_${version}_checksums.txt"
release="https://github.com/fullstorydev/grpcurl/releases/download/v$version"
curl --fail --silent --show-error --location "$release/$archive" --output "$archive"
curl --fail --silent --show-error --location "$release/$checksums" --output "$checksums"
grep -F "  $archive" "$checksums" | shasum -a 256 -c -
tar -xzf "$archive" grpcurl
./grpcurl -version
