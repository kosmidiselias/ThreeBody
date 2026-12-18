#!/bin/zsh
# Builds the browser version of Chaos as a static site, ready for GitHub Pages.
#
#   tools/publish-web.sh [base-path] [output-dir]
#
# base-path is where the site will live on its host: "/" for a site of its own, or
# "/<repository>/" for a GitHub Pages project site. Defaults to "/".
# The Release build compiles .NET ahead of time to WebAssembly (about 12 minutes).
set -euo pipefail
cd "${0:A:h}/.."

base="${1:-/}"
[[ "$base" == /* ]] || base="/$base"
[[ "$base" == */ ]] || base="$base/"
out="${2:-artifacts/web}"

rm -rf "$out"
dotnet publish ThreeBody.Web -c Release -o "$out.build" -nologo -v:q
mv "$out.build/wwwroot" "$out"
rm -rf "$out.build"

# The page's base address, so the app finds its files under base-path.
sed -i '' "s|<base href=\"/\" />|<base href=\"$base\" />|" "$out/index.html"
# Pre-compressed copies: GitHub Pages compresses on its own and never serves these.
find "$out" \( -name "*.br" -o -name "*.gz" \) -delete
# GitHub Pages: serve folders that start with "_" (Jekyll would hide _framework),
# and send unknown addresses to the app.
touch "$out/.nojekyll"
cp "$out/index.html" "$out/404.html"

echo "Built $(du -sh "$out" | cut -f1) into $out (base $base)"
