#!/usr/bin/env bash
set -euo pipefail

runtime_identifier="win-x64"
configuration="Release"
channel="local-alpha"
allow_dev_overrides="false"
skip_publish="false"

usage() {
  cat <<'USAGE'
Usage: bash scripts/package-zellij-samplehost-portable.sh <release-id> [options]

Creates a local/manual alpha framework-dependent portable ZIP for the non-packable Zellij SampleHost from WSL/Linux.
This route publishes a win-x64 loose folder for extracted-folder review, writes package notes/manifests/checksums,
and zips the folder. The package requires an installed .NET 10 x64 Runtime or SDK. It does not stage Windows
current-RID sidecars from WSL; resulting artifacts are dev-snapshot/local-sidecar-dependent unless a separate
Windows/PowerShell-capable route stages sidecars.

Arguments:
  <release-id>                 Required package release ID/profile label used in the package marker and mutable state root.
                               Input is normalized to lowercase before validation/use. After normalization, must be
                               1..64 chars: lowercase ASCII letters, digits, '.', '_', '-'; start with letter/digit;
                               not end with '.', not be source-dev, and not be a Windows reserved device name.

Options:
  --runtime-identifier <rid>  Runtime identifier. Only win-x64 is supported in this alpha slice.
  --configuration <config>    Build configuration. Default: Release.
  --channel <channel>         Package marker channel. Default: local-alpha.
  --allow-dev-overrides       Mark the package marker as dev-override/dev-snapshot capable.
  --skip-publish              Reuse the current artifacts/portable-zellij/publish/<rid> folder.
  -h, --help                  Show this help.
USAGE
}

validate_release_id() {
  local value="$1"
  local reserved_base
  if ! [[ "$value" =~ ^[a-z0-9][a-z0-9._-]{0,63}$ ]] || [[ "$value" == *. ]] || [[ "$value" == "source-dev" ]]; then
    printf 'Release ID is required as the first argument. Input is normalized to lowercase before validation/use; after normalization it must be 1..64 chars of lowercase ASCII letters, digits, . _ -, start with a letter/digit, not end with ., not be source-dev, and not be a Windows reserved device name.\n' >&2
    exit 2
  fi

  reserved_base="${value%%.*}"
  case "$reserved_base" in
    con|prn|aux|nul|com[1-9]|lpt[1-9])
      printf 'Release ID must not be a Windows reserved device name, including extensions: %s\n' "$value" >&2
      exit 2
      ;;
  esac
}

if [ "$#" -eq 0 ]; then
  printf 'Missing required first argument: <release-id>.\n' >&2
  usage >&2
  exit 2
fi

case "$1" in
  -h|--help)
    usage
    exit 0
    ;;
  -* )
    printf 'Missing required first argument before options: <release-id>.\n' >&2
    usage >&2
    exit 2
    ;;
esac

install_id="$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]')"
validate_release_id "$install_id"
shift

while [ "$#" -gt 0 ]; do
  case "$1" in
    --runtime-identifier)
      runtime_identifier="${2:?--runtime-identifier requires a value}"
      shift 2
      ;;
    --configuration)
      configuration="${2:?--configuration requires a value}"
      shift 2
      ;;
    --channel)
      channel="${2:?--channel requires a value}"
      shift 2
      ;;
    --allow-dev-overrides)
      allow_dev_overrides="true"
      shift
      ;;
    --skip-publish)
      skip_publish="true"
      shift
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      printf 'Unknown option: %s\n' "$1" >&2
      usage >&2
      exit 2
      ;;
  esac
done

runtime_identifier="$(printf '%s' "$runtime_identifier" | tr '[:upper:]' '[:lower:]')"
if [ "$runtime_identifier" != "win-x64" ]; then
  printf 'This local/manual alpha portable packaging route supports only win-x64.\n' >&2
  exit 2
fi

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd -- "$script_dir/.." && pwd)"
project="$repo_root/samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj"
launcher_helper_project="$repo_root/tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"
artifacts_root="$repo_root/artifacts/portable-zellij"
publish_root="$artifacts_root/publish/$runtime_identifier"
mkdir -p "$artifacts_root"

print_path_status() {
  local label="$1"
  local path="$2"
  if [ -e "$path" ]; then
    printf '  %s: %s (exists: true)\n' "$label" "$path" >&2
  else
    printf '  %s: %s (exists: false)\n' "$label" "$path" >&2
  fi
}

print_launcher_publish_failure_context() {
  local launcher_project_dir
  launcher_project_dir="$(cd -- "$(dirname -- "$launcher_helper_project")" && pwd)"
  printf 'Launcher helper publish failed; diagnostic paths:\n' >&2
  print_path_status "launcher project" "$launcher_helper_project"
  print_path_status "launcher bin RID folder" "$launcher_project_dir/bin/$configuration/net10.0/$runtime_identifier"
  print_path_status "launcher obj RID folder" "$launcher_project_dir/obj/$configuration/net10.0/$runtime_identifier"
  print_path_status "package publish root" "$publish_root"
}

app_version="$(python3 - "$repo_root/Directory.Build.props" <<'PY'
import sys
import xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
value = None
for group in root.findall('PropertyGroup'):
    node = group.find('OpenCodeAvaloniaPackageVersion')
    if node is not None and node.text and node.text.strip():
        value = node.text.strip()
        break
print(value or '0.1.0-preview.1')
PY
)"
commit="$(git -C "$repo_root" rev-parse HEAD)"
short_commit="$(git -C "$repo_root" rev-parse --short=12 HEAD)"
dirty="false"
if [ -n "$(git -C "$repo_root" status --porcelain)" ]; then
  dirty="true"
fi

artifact_kind="local-alpha"
if [ "$dirty" = "true" ] || [ "$allow_dev_overrides" = "true" ]; then
  artifact_kind="dev-snapshot"
fi

zip_name="opencodeavalonia-$install_id.$runtime_identifier.zip"
zip_path="$artifacts_root/$zip_name"
zip_checksum_path="$artifacts_root/$zip_name.sha256"

rm -f "$zip_path" "$zip_checksum_path"

validate_required_app_files() {
  local missing="false"
  local required=(
    "OpenCodeAvalonia.ZellijSampleHost.exe"
    "OpenCodeAvalonia.ZellijSampleHost.dll"
    "OpenCodeAvalonia.ZellijSampleHost.deps.json"
    "OpenCodeAvalonia.ZellijSampleHost.runtimeconfig.json"
    "OpenCodeAvalonia.OpenCodeLauncher.exe"
    "OpenCodeAvalonia.OpenCodeLauncher.dll"
    "OpenCodeAvalonia.OpenCodeLauncher.deps.json"
    "OpenCodeAvalonia.OpenCodeLauncher.runtimeconfig.json"
    "opencode-package-windows.cmd"
    "opencode-package-wsl.cmd"
    "open-opencode-package.ps1"
  )
  for name in "${required[@]}"; do
    if [ ! -f "$publish_root/$name" ]; then
      printf 'Publish folder is missing required app file: %s\n' "$publish_root/$name" >&2
      missing="true"
    fi
  done
  if [ "$missing" = "true" ]; then
    exit 2
  fi
}

validate_framework_dependent_package() {
  python3 - "$publish_root" <<'PY'
import json
import os
import re
import sys

publish_root = sys.argv[1]
app_names = [
    'OpenCodeAvalonia.ZellijSampleHost',
    'OpenCodeAvalonia.OpenCodeLauncher',
]
runtimepack_pattern = re.compile(r'runtimepack\.Microsoft\.(?:NETCore|WindowsDesktop)\.App\.Runtime\.', re.IGNORECASE)
runtime_sentinel_names = {
    'coreclr.dll',
    'clrjit.dll',
    'hostfxr.dll',
    'hostpolicy.dll',
    'system.private.corelib.dll',
    'createdump.exe',
}
violations = []

for app_name in app_names:
    deps_path = os.path.join(publish_root, f'{app_name}.deps.json')
    runtimeconfig_path = os.path.join(publish_root, f'{app_name}.runtimeconfig.json')
    try:
        deps_text = open(deps_path, 'r', encoding='utf-8').read()
    except OSError as exc:
        violations.append(f'could not read {os.path.relpath(deps_path, publish_root)}: {exc}')
    else:
        if runtimepack_pattern.search(deps_text):
            violations.append(f'{os.path.basename(deps_path)} references a bundled .NET runtime pack; publish must be framework-dependent')

    try:
        with open(runtimeconfig_path, 'r', encoding='utf-8') as handle:
            runtimeconfig = json.load(handle)
    except (OSError, json.JSONDecodeError) as exc:
        violations.append(f'could not parse {os.path.relpath(runtimeconfig_path, publish_root)}: {exc}')
        continue

    runtime_options = runtimeconfig.get('runtimeOptions')
    if not isinstance(runtime_options, dict):
        violations.append(f'{os.path.basename(runtimeconfig_path)} is missing runtimeOptions')
        continue
    if 'includedFrameworks' in runtime_options:
        violations.append(f'{os.path.basename(runtimeconfig_path)} contains includedFrameworks self-contained metadata')
    framework = runtime_options.get('framework')
    frameworks = runtime_options.get('frameworks')
    has_framework = isinstance(framework, dict) and bool(framework)
    has_frameworks = isinstance(frameworks, list) and len(frameworks) > 0
    if not has_framework and not has_frameworks:
        violations.append(f'{os.path.basename(runtimeconfig_path)} does not declare runtimeOptions.framework or runtimeOptions.frameworks for installed .NET')

for current, directories, files in os.walk(publish_root):
    directories.sort()
    for name in files:
        if name.lower() in runtime_sentinel_names:
            rel = os.path.relpath(os.path.join(current, name), publish_root).replace(os.sep, '/')
            violations.append(f'packaged .NET runtime sentinel file is not allowed in a framework-dependent package: {rel}')

if violations:
    for violation in violations:
        print(violation, file=sys.stderr)
    raise SystemExit('Framework-dependent package validation failed.')
PY
}

if [ "$skip_publish" != "true" ]; then
  rm -rf "$publish_root"
  mkdir -p "$publish_root"
  dotnet restore "$project" \
    -r "$runtime_identifier" \
    -p:OpenCodeAvaloniaEnsureDevSidecar=false \
    -p:OpenCodeAvaloniaPackageManagedWslSidecar=false
  dotnet clean "$project" \
    -c "$configuration" \
    -r "$runtime_identifier" \
    -p:OpenCodeAvaloniaEnsureDevSidecar=false \
    -p:OpenCodeAvaloniaPackageManagedWslSidecar=false \
    -p:DebugType=none \
    -p:DebugSymbols=false
  dotnet publish "$project" \
    -c "$configuration" \
    -r "$runtime_identifier" \
    --self-contained false \
    -p:OpenCodeAvaloniaEnsureDevSidecar=false \
    -p:OpenCodeAvaloniaPackageManagedWslSidecar=false \
    -p:DebugType=none \
    -p:DebugSymbols=false \
    -p:EmbedUntrackedSources=false \
    -p:EnableSourceLink=false \
    -p:PublishRepositoryUrl=false \
    -o "$publish_root"
  dotnet restore "$launcher_helper_project" \
    -r "$runtime_identifier"
  dotnet clean "$launcher_helper_project" \
    -c "$configuration" \
    -r "$runtime_identifier" \
    -p:DebugType=none \
    -p:DebugSymbols=false
  if dotnet publish "$launcher_helper_project" \
    -c "$configuration" \
    -r "$runtime_identifier" \
    --self-contained false \
    -p:DebugType=none \
    -p:DebugSymbols=false \
    -p:EmbedUntrackedSources=false \
    -p:EnableSourceLink=false \
    -p:PublishRepositoryUrl=false \
    -o "$publish_root"; then
    :
  else
    launcher_publish_status=$?
    print_launcher_publish_failure_context
    exit "$launcher_publish_status"
  fi
else
  if [ ! -d "$publish_root" ]; then
    printf 'Skip-publish requested, but publish folder does not exist: %s\n' "$publish_root" >&2
    exit 2
  fi
fi
rm -f \
  "$publish_root/opencodeavalonia-package.json" \
  "$publish_root/README-PORTABLE.md" \
  "$publish_root/SHA256SUMS.txt"
cp "$repo_root/scripts/package-launchers/opencode-package-windows.cmd" "$publish_root/opencode-package-windows.cmd"
cp "$repo_root/scripts/package-launchers/opencode-package-wsl.cmd" "$publish_root/opencode-package-wsl.cmd"
cp "$repo_root/scripts/open-opencode-package.ps1" "$publish_root/open-opencode-package.ps1"
validate_required_app_files
validate_framework_dependent_package

python3 - "$publish_root" <<'PY'
import os
import sys

publish_root = sys.argv[1]
for current, directories, files in os.walk(publish_root):
    directories.sort()
    for name in files:
        if name.lower().endswith('.pdb'):
            os.remove(os.path.join(current, name))
PY

python3 - "$publish_root/opencodeavalonia-package.json" "$install_id" "$app_version" "$commit" "$channel" "$runtime_identifier" "$allow_dev_overrides" <<'PY'
import json
import sys
path, install_id, app_version, commit, channel, rid, allow_dev = sys.argv[1:]
manifest = {
    'schemaVersion': 1,
    'installId': install_id,
    'appVersion': app_version,
    'commit': commit,
    'channel': channel,
    'runtimeIdentifier': rid,
    'sidecarIdentity': f'local/dev-sidecar-dependent from WSL package route; inspect app-local runtimes/{rid}/native and managed WSL runtimes/linux-x64/native when separately staged',
    'allowDevOverrides': allow_dev == 'true',
    'validationCaveats': 'WSL local/manual alpha artifact; Windows current-RID sidecar not staged by this script; CI not run by this script; checksums are corruption evidence, not signing or attestation',
}
with open(path, 'w', encoding='utf-8') as handle:
    json.dump(manifest, handle, indent=2)
    handle.write('\n')
PY

cp "$repo_root/LICENSE" "$publish_root/LICENSE"
cp "$repo_root/NOTICE" "$publish_root/NOTICE"

cat > "$publish_root/README-PORTABLE.md" <<README
# OpenCodeAvalonia Zellij SampleHost Portable Package

Local/manual alpha framework-dependent portable ZIP for direct extracted-folder review. It is not an installer, signed release, attested artifact, SBOM, or public release-candidate claim.

- App version: $app_version
- Commit: $commit
- Dirty source at package time: $dirty
- RID: $runtime_identifier
- Release ID / install id: $install_id
- Channel: $channel
- Mutable state root on launch: %LOCALAPPDATA%/OpenCodeAvalonia/$install_id/
- Source/dev mutable state root: %LOCALAPPDATA%/OpenCodeAvalonia/source-dev/
- CI: not run by this script

Prerequisite: install the .NET 10 x64 Runtime or SDK on the Windows machine before launching the packaged EXEs. This ZIP is portable in the extracted-folder/installer-free sense; it does not bundle the .NET runtime.

Direct EXE launch reads \`opencodeavalonia-package.json\` next to the executable. Release-profile packages reject ambient development sidecar override variables unless this artifact is explicitly marked as a dev-snapshot route.

Manual provider setup launchers are included next to the executable:

- \`opencode-package-windows.cmd\` runs the packaged repo-selected Windows OpenCode executable directly with inherited console IO, isolated \`%LOCALAPPDATA%/OpenCodeAvalonia/$install_id/sidecar-state/\` OpenCode config/data/cache/state, \`HOME\`, neutral cwd, and \`OPENCODE_DISABLE_AUTOUPDATE=1\`.
- \`opencode-package-wsl.cmd\` provisions/resolves the packaged \`runtimes/linux-x64/native\` asset through \`OpenCodeAvalonia.OpenCodeLauncher.exe\`, then runs the repo-selected Linux OpenCode executable directly in WSL with isolated native \`\$HOME/.local/state/opencodeavalonia/$install_id/sidecar-state/\` state. Windows and WSL provider credentials/config are separate physical stores that share only the install label.

Use these launchers manually for OpenCode's own provider setup flow and close the SampleHost before configuring the same profile. They do not launch through \`serve\`, do not use ambient \`opencode\` from \`PATH\`, and accept raw OpenCode CLI arguments only when invoked with the explicit \`-Cli\` switch; no-argument launch opens the OpenCode TUI.

This WSL/Linux packaging route does not stage a Windows current-RID sidecar. Treat the artifact as local/dev-sidecar-dependent unless a Windows/PowerShell-capable packaging or sidecar-staging route separately proves app-local \`runtimes/$runtime_identifier/native/\` contents. Managed Ubuntu WSL package assets, when separately staged, must use the package \`runtimes/linux-x64/native/\` layout.

Checksums in \`SHA256SUMS.txt\` help detect accidental corruption only; they are not signing, attestation, or release-grade authenticity evidence.
README

python3 - "$publish_root" "$repo_root" <<'PY'
import os
import sys

publish_root, repo_root = sys.argv[1:]
forbidden_components = {'.git', 'obj', 'artifacts', 'runtime-storage', 'autosaves', 'snapshots', 'sidecar-state', '.opencode'}
forbidden_files = {'shell-state.json', 'opencode.db', 'plugin-meta.json', 'auth.json', 'config.json', 'opencode.json'}
content_needles = [
    repo_root.encode('utf-8'),
    repo_root.replace(os.sep, '/').encode('utf-8'),
    b'/home/operator/source/repos',
]
owned_debug_needles = [b'/obj/Release/', b'\\obj\\Release\\', b'.pdb']
violations = []

for current, directories, files in os.walk(publish_root):
    directories.sort()
    files.sort()
    rel_dir = os.path.relpath(current, publish_root)
    dir_parts = [] if rel_dir == '.' else rel_dir.replace(os.sep, '/').split('/')
    for part in dir_parts:
        if part in forbidden_components:
            violations.append(f'forbidden directory component: {rel_dir}')
    for name in files:
        full = os.path.join(current, name)
        rel = os.path.relpath(full, publish_root).replace(os.sep, '/')
        parts = rel.split('/')
        if any(part in forbidden_components for part in parts[:-1]):
            violations.append(f'forbidden file location: {rel}')
        if name in forbidden_files or name.endswith('.pdb'):
            violations.append(f'forbidden file: {rel}')
        file_size = os.path.getsize(full)
        if file_size <= 100_000_000:
            try:
                with open(full, 'rb') as handle:
                    raw_content = handle.read()
            except OSError as exc:
                violations.append(f'could not scan package file {rel}: {exc}')
                continue
            if any(needle and needle in raw_content for needle in content_needles):
                violations.append(f'source checkout path leakage in {rel}')
            is_owned_binary = rel.startswith('OpenCodeAvalonia.') and rel.lower().endswith('.dll')
            if is_owned_binary and (b'RSDS' in raw_content or any(needle in raw_content for needle in owned_debug_needles)):
                violations.append(f'embedded PDB debug path in {rel}')

if violations:
    for violation in violations:
        print(violation, file=sys.stderr)
    raise SystemExit('Package leak scan failed.')
PY

python3 - "$publish_root" "$zip_path" "$zip_name" "$zip_checksum_path" <<'PY'
import hashlib
import os
import sys
import zipfile

publish_root, zip_path, zip_name, zip_sums_path = sys.argv[1:]
entries = []
for current, directories, files in os.walk(publish_root):
    directories.sort()
    for name in sorted(files):
        full = os.path.join(current, name)
        rel = os.path.relpath(full, publish_root).replace(os.sep, '/')
        if rel == 'SHA256SUMS.txt':
            continue
        with open(full, 'rb') as handle:
            digest = hashlib.sha256(handle.read()).hexdigest()
        entries.append((rel, digest))

with open(os.path.join(publish_root, 'SHA256SUMS.txt'), 'w', encoding='ascii', newline='\n') as handle:
    for rel, digest in entries:
        handle.write(f'{digest}  {rel}\n')

if os.path.exists(zip_path):
    os.remove(zip_path)
with zipfile.ZipFile(zip_path, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
    for current, directories, files in os.walk(publish_root):
        directories.sort()
        for name in sorted(files):
            full = os.path.join(current, name)
            rel = os.path.relpath(full, publish_root).replace(os.sep, '/')
            archive.write(full, rel)

with open(zip_path, 'rb') as handle:
    zip_digest = hashlib.sha256(handle.read()).hexdigest()
with open(zip_sums_path, 'w', encoding='ascii', newline='\n') as handle:
    handle.write(f'{zip_digest}  {zip_name}\n')
PY

printf 'Portable package: %s\n' "$zip_path"
printf 'Publish folder: %s\n' "$publish_root"
printf 'Package marker: %s\n' "$publish_root/opencodeavalonia-package.json"
