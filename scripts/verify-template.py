"""Check a Unity template against the sibling UPM sources before importing in Unity."""
import json
import re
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


def verify_ui(assets, kit, flow):
    # The original project also has a VN demo with the same names. Only scan the installed roots.
    seen = {}
    for folder in (assets, kit, flow):
        for meta in folder.rglob('*.meta'):
            if any(part.endswith('~') for part in meta.parts):
                continue
            asset = meta.with_suffix('')
            key = guid(asset)
            if key in seen:
                raise ValueError(f'Duplicate GUID {key}: {asset} and {seen[key]}')
            seen[key] = asset

    installed = {read(f)['name'] for f in assets.rglob('*.asmdef')}
    for path in (kit, flow / 'Runtime', flow / 'Editor'):
        for asm in path.rglob('*.asmdef'):
            name = read(asm)['name']
            if name in installed:
                raise ValueError(f'Duplicate UI assembly in Assets: {name}')

    # Check the screen's script and Presentation after moving sources to Packages.
    count = 0
    for prefab in (assets / 'KedUI/Screens').glob('*/Prefabs/*.prefab'):
        screen = prefab.parent.parent.name
        script = kit / 'Screens' / screen / 'Scripts' / (prefab.stem + '.cs')
        body = prefab.read_text()
        if not script.exists() and f'Ked.Samples.UI::Ked.Samples.UI.{prefab.stem}' not in body:
            continue  # A template can also build its own screens.
        if 'guid: ' + guid(script) not in body:
            raise ValueError(f'Screen has lost its script: {prefab}')
        key_match = re.search(r'UIViewKey\("([^"]+)"\)', script.read_text())
        if not key_match:
            raise ValueError(f'Missing view key: {script}')
        key = key_match[1]
        style = prefab.parent.parent / 'Presentation' / (key + 'Presentation.asset')
        if not any(line.strip() == f'presentationId: {key}' for line in style.read_text().splitlines()):
            raise ValueError(f'Presentation key mismatch: {style}')
        count += 1
    print(f'UI assets checked ({count} screen prefabs, {len(seen)} unique GUIDs)')


def verify(root):
    packages = root / 'Packages'
    manifest = read(packages / 'manifest.json')['dependencies']
    lock = read(packages / 'packages-lock.json')['dependencies']
    expected = {
        'com.ked.command-executor': ('ked-command-executor', 'Ked.CommandExecutor'),
        'com.ked.progression': ('ked-progression-runtime', 'Ked.Progression'),
        'com.ked.presentation': ('ked-presentation-runtime', 'Ked.Presentation'),
    }
    kit = 'com.ked.novel-ui'
    flow = 'com.ked.ui-presentation-flow'
    if kit in manifest or kit in lock:
        expected[kit] = ('ked-presentation-runtime', 'Ked.NovelUI')
    if kit in expected or flow in manifest or flow in lock:
        expected[flow] = ('UIPresentationFlow', 'UIPresentationFlow')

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

    if kit in sources:
        for dependency in (flow, 'com.ked.presentation', 'com.ked.progression'):
            version = read(sources[dependency] / 'package.json')['version']
            if lock[kit]['dependencies'].get(dependency) != version:
                raise ValueError(f'Novel UI requires a different version of {dependency}')
        verify_ui(root / 'Assets', sources[kit], sources[flow])


if __name__ == '__main__':
    verify(Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path.cwd())
