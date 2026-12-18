#!/bin/zsh
# Puts the built web site (tools/publish-web.sh /ThreeBody/) on the gh-pages branch, which GitHub Pages serves at
# https://kosmidiselias.github.io/ThreeBody/. The branch holds one commit, replaced on every deploy, so old builds
# of the WebAssembly runtime don't pile up in the repository.
#
#   tools/deploy-pages.sh [site-dir]
set -euo pipefail
repo="${0:A:h:h}"
cd "$repo"

site="${1:-artifacts/web}"
[[ -f "$site/index.html" && -f "$site/.nojekyll" ]] || { echo "No built site in $site: run tools/publish-web.sh /ThreeBody/ first" >&2; exit 1; }
grep -q '<base href="/ThreeBody/" />' "$site/index.html" || { echo "$site was built for another address: run tools/publish-web.sh /ThreeBody/" >&2; exit 1; }

source_commit=$(git rev-parse --short HEAD)
remote=$(git remote get-url origin)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

cp -R "$site/." "$work/"
cd "$work"
git init -q -b gh-pages
git add -A
git -c user.name="$(git -C "$repo" config user.name)" -c user.email="$(git -C "$repo" config user.email)" \
    commit -q -m "Web site built from $source_commit"
git push -q --force "$remote" gh-pages
echo "Deployed $(du -sh . | cut -f1) from $source_commit to gh-pages"
