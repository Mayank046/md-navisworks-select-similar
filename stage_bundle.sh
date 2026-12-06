#!/bin/bash
# Stage the Autodesk ApplicationPlugins bundle for the no-admin installer.
# Author: MD (Mayank Dholariya)
# Run after build_all.sh (needs build/<year>/MDSelectSimilar.dll for 2017-2027).
# Result: stage/MD.MDSelectSimilar.bundle/ and stage/MDTabCount/ (build tools/MDTabCount first, see tools/MDTabCount/README.md).
set -euo pipefail
cd "$(dirname "$0")"
B=stage/MD.MDSelectSimilar.bundle
rm -rf "$B"; mkdir -p "$B/Contents"
cp installer/PackageContents.xml "$B/"
cp icon/MDSelectSimilar.ico "$B/Contents/"
for y in 2017 2018 2019 2020 2021 2022 2023 2024 2025 2026 2027; do
  test -f build/$y/MDSelectSimilar.dll || { echo "missing build/$y/MDSelectSimilar.dll - run ./build_all.sh"; exit 1; }
  D="$B/Contents/$y"; mkdir -p "$D/Images" "$D/en-US"
  cp build/$y/MDSelectSimilar.dll "$D/"
  cp installer/ribbon/MDSelectSimilar.xaml "$D/"
  cp installer/ribbon/MDSelectSimilar.xaml "$D/en-US/"
  cp icon/MDSelectSimilar_16.png icon/MDSelectSimilar_32.png "$D/Images/"
done
mkdir -p stage/MDTabCount
if [[ -f tools/MDTabCount/src/MDTabCount/bin/Release/net48/MDTabCount.exe ]]; then
  cp tools/MDTabCount/src/MDTabCount/bin/Release/net48/* stage/MDTabCount/
else
  echo "note: tools/MDTabCount not built; the installer will skip the add-in count warning"
fi
echo "Staged $B"
