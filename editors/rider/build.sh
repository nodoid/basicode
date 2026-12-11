#!/usr/bin/env bash
# Builds the Rider plugin against an installed Rider distribution and packages a plugin zip.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
rider="${RIDER_HOME:-/Applications/Rider.app/Contents}"
jar_tool="jar"
build="$root/editors/rider/build"

if [[ ! -d "$rider" ]]; then
  echo "Rider not found at $rider; set RIDER_HOME to <Rider.app>/Contents" >&2
  exit 1
fi

rm -rf "$build"
mkdir -p "$build/classes" "$build/jar/META-INF"

classpath="$(find "$rider" -name '*.jar' -print | tr '\n' ':')"
javac --release 17 -cp "$classpath" -d "$build/classes" $(find "$root/editors/rider/src" -name '*.java')
cp -R "$build/classes/." "$build/jar/"
cp "$root/editors/rider/resources/META-INF/plugin.xml" "$build/jar/META-INF/plugin.xml"

staging="$root/dist/_rider/BasiCode4"
mkdir -p "$staging/lib"
"$jar_tool" --create --file "$staging/lib/BasiCode4Rider.jar" -C "$build/jar" .

(cd "$root/dist/_rider" && zip -X -q -r "$root/dist/BasiCode4-Rider-1.0.0.zip" BasiCode4)
rm -rf "$root/dist/_rider"
echo "Built: $root/dist/BasiCode4-Rider-1.0.0.zip"
