"""Check a Unity template against the sibling UPM sources before importing in Unity."""
import json
import re
import subprocess
import sys
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def guid(asset):
    meta = Path(str(asset) + '.meta')
    match = re.search(r'^guid: ([a-f0-9]{32})$', meta.read_text(), re.M)
    if not match or not asset.exists():
        raise ValueError(f'Invalid asset or GUID: {asset}')
    return match[1]


def verify_ui(assets, flow):
    # The original project also has a VN demo with the same names. Only scan the installed roots.
    seen = {}
    for folder in (assets, flow):
        for meta in folder.rglob('*.meta'):
            if any(part.endswith('~') for part in meta.parts):
                continue
            asset = meta.with_suffix('')
            key = guid(asset)
            if key in seen:
                raise ValueError(f'Duplicate GUID {key}: {asset} and {seen[key]}')
            seen[key] = asset

    installed = set()
    for asm in assets.rglob('*.asmdef'):
        name = read(asm)['name']
        if name in installed:
            raise ValueError(f'Duplicate assembly in Assets: {name}')
        installed.add(name)
    for path in (flow / 'Runtime', flow / 'Editor'):
        for asm in path.rglob('*.asmdef'):
            name = read(asm)['name']
            if name in installed:
                raise ValueError(f'Duplicate UI assembly in Assets: {name}')

    print(f'UI assets checked ({len(seen)} unique GUIDs)')


def verify(root):
    packages = root / 'Packages'
    manifest = read(packages / 'manifest.json')['dependencies']
    lock = read(packages / 'packages-lock.json')['dependencies']
    expected = {
        'com.ked.command-executor': ('ked-command-executor', 'Ked.CommandExecutor'),
        'com.ked.progression': ('ked-progression-runtime', 'Ked.Progression'),
        'com.ked.presentation': ('ked-presentation-runtime', 'Ked.Presentation'),
    }
    flow = 'com.ked.ui-presentation-flow'
    expected[flow] = ('UIPresentationFlow', 'UIPresentationFlow')
    for name, entry in manifest.items():
        if entry.startswith('file:') and not (packages / entry[5:] / 'package.json').is_file():
            raise ValueError(f'Missing local package: {name}')

    sources = {}
    for name, (repo, folder) in expected.items():
        path = f'../../{repo}/Assets/{folder}'
        sources[name] = (packages / path).resolve()
        package = read(sources[name] / 'package.json')
        entry = lock[name]
        if manifest[name] != 'file:' + path or entry['version'] != manifest[name]:
            raise ValueError(f'{name}: manifest and lock must point to {path}')
        if entry['source'] != 'local' or entry['depth'] != 0:
            raise ValueError(f'{name}: expected direct local package')
        if package['name'] != name or entry['dependencies'] != package.get('dependencies', {}):
            raise ValueError(f'{name}: package or dependencies mismatch')
        for suffix in ('', '.meta'):
            if (root / 'Assets' / (folder + suffix)).exists():
                raise ValueError(f'{name}: duplicate source in Assets')
        print(f'{name} {package["version"]} OK')

    verify_ui(root / 'Assets', sources[flow])
    local_check = root / 'scripts/verify-ui.py'
    if local_check.is_file():
        subprocess.run([sys.executable, str(local_check)], check=True)


if __name__ == '__main__':
    verify(Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path.cwd())
