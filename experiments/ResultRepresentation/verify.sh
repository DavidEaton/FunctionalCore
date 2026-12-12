#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
build=(dotnet build Consumer -c Release --no-restore --disable-build-servers -m:1)
dotnet restore Consumer --disable-build-servers -m:1
"${build[@]}"
dotnet run --project Consumer -c Release --no-build

reject() {
    local probe=$1 output
    shift
    if output=$("${build[@]}" "-p:Probe=$probe" 2>&1); then
        echo "Unexpected success for $probe" >&2
        exit 1
    fi
    for diagnostic in "$@"; do
        if ! grep -Eq "Probes/${probe}\.txt\(.*error ${diagnostic}:" <<< "$output"; then
            echo "$output" >&2
            exit 1
        fi
    done
    echo "$probe rejected ($*)"
}

reject Missing CS8509
reject HierarchyMissing CS8509
reject NativeMissing CS8509
reject Outside CS9382
reject Sealed CS0509
reject Constructor CS1729
reject Copy CS0200
reject CopyError CS0200
reject ObjectInitializer CS1729 CS0200
