"""Repair selected Fantasy landscape dependencies; read-only library, original GUIDs.
The common extractor cannot follow old binary prefabs/materials. Unity reserializes these
as YAML on import; rerun this after Refresh to follow the newly readable dependencies.
"""
from pathlib import Path
import re
import tarfile

project = Path(__file__).resolve().parents[4]
dest = project / 'Assets/_Game/Art/Hub/Kit/MarketGoodsC'
assert dest.is_dir() and project.name == 'Dungeon-Game'
package = Path('D:/GameAssets/asset-store/Asset Store-5.x/Pxltiger/3D ModelsEnvironments/Fantasy landscape.unitypackage')
with tarfile.open(package) as tar:
    members = {m.name: m for m in tar.getmembers() if m.isfile()}
    pending = set()
    for prefab in list(dest.rglob('*.prefab')) + list(dest.rglob('*.mat')):
        pending.update(x.decode() for x in re.findall(rb'guid: ([a-f0-9]{32})', prefab.read_bytes()))
    seen = set()
    while pending:
        guid = pending.pop()
        if guid in seen or guid + '/pathname' not in members:
            continue
        seen.add(guid)
        data = tar.extractfile(guid + '/asset').read()
        meta = tar.extractfile(guid + '/asset.meta').read()
        pending.update(x.decode() for x in re.findall(rb'guid: ([a-f0-9]{32})', data + meta) if x.decode() not in seen)
        source = tar.extractfile(guid + '/pathname').read().decode('utf-8-sig').splitlines()[0].strip()
        relative = Path(source).relative_to('Assets/FantasyEnvironments')
        target = dest / relative
        assert target.resolve().is_relative_to(dest.resolve())
        target.parent.mkdir(parents=True, exist_ok=True)
        if not target.exists():
            Path(str(target) + '.meta').write_bytes(meta)
            target.write_bytes(data)
            print(relative)
print('Dependencies resolved:', len(seen))
