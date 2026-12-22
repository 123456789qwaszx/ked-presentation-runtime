"""Check a Unity template against the sibling UPM sources before importing in Unity."""
import json
import sys
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def verify(root):
    packages = root / 'Packages'
    manifest = read(packages / 'manifest.json')['dependencies']
    lock = read(packages / 'packages-lock.json')['dependencies']
    for name, repo, folder in [
        ('com.ked.command-executor', 'ked-command-executor', 'Ked.CommandExecutor'),
        ('com.ked.progression', 'ked-progression-runtime', 'Ked.Progression'),
        ('com.ked.presentation', 'ked-presentation-runtime', 'Ked.Presentation'),
    ]:
        path = f'../../{repo}/Assets/{folder}'
        package = read(packages / path / 'package.json')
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


if __name__ == '__main__':
    verify(Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path.cwd())
