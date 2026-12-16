#!/usr/bin/env bash
# Puts direct download links above a release's notes. Usage: release-notes.sh <tag>   (needs gh and GITHUB_REPOSITORY)
set -euo pipefail

tag=$1
files="https://github.com/$GITHUB_REPOSITORY/releases/download/$tag"
raw="https://raw.githubusercontent.com/$GITHUB_REPOSITORY/$tag"
image="ghcr.io/${GITHUB_REPOSITORY,,}:${tag#v}"

notes=$(gh release view "$tag" --repo "$GITHUB_REPOSITORY" --json body --jq .body)
if [[ "$notes" == "## Download"* ]]; then exit 0; fi

cat >release-notes.md <<NOTES
## Download

| | |
|---|---|
| **Windows** | [**Installer**]($files/PenguinTwitchBot-Windows-x64-Setup.exe) · [portable zip]($files/PenguinTwitchBot-Windows-x64-Portable.zip) |
| Windows on ARM | [Installer]($files/PenguinTwitchBot-Windows-arm64-Setup.exe) · [portable zip]($files/PenguinTwitchBot-Windows-arm64-Portable.zip) |
| **Linux** | \`curl -fsSL $raw/packaging/linux/install.sh \| bash -s -- --version $tag\`<br>or [x64]($files/PenguinTwitchBot-Linux-x64.tar.gz) · [ARM64]($files/PenguinTwitchBot-Linux-arm64.tar.gz) |
| **macOS** | [Apple silicon]($files/PenguinTwitchBot-macOS-arm64.zip) · [Intel]($files/PenguinTwitchBot-macOS-x64.zip) |
| **Docker** | \`$image\` with [compose.yaml]($raw/compose.yaml) |

Already running the bot? Use its **Updates** page instead, unless the notes below say otherwise. The \`-update.zip\` files under Assets are for the bot's own updater, so you don't need them.

---

$notes
NOTES
gh release edit "$tag" --repo "$GITHUB_REPOSITORY" --notes-file release-notes.md
