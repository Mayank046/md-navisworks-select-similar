#!/bin/bash
# Build and test MDTabCount. Author: MD (Mayank Dholariya)
set -e
cd "$(dirname "$0")"
export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet}
export PATH=$DOTNET_ROOT:$PATH
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet test tests/MDTabCount.Tests/MDTabCount.Tests.csproj -c Release -nologo --nologo
dotnet build src/MDTabCount/MDTabCount.csproj -c Release -f net48 -nologo
dotnet build src/MDTabCount/MDTabCount.csproj -c Release -f net8.0 -nologo
echo "net48 EXE: src/MDTabCount/bin/Release/net48/MDTabCount.exe"
ls -la src/MDTabCount/bin/Release/net48/MDTabCount.exe src/MDTabCount/bin/Release/net8.0/MDTabCount.dll
