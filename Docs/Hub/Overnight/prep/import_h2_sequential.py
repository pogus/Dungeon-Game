import json,re,sys,tarfile,shutil,gzip
from pathlib import Path
sys.path.insert(0,'D:/GameAssets/_tools')
import library_server as ls
pack=sys.argv[1] if len(sys.argv)>1 else 'Medieval Nordic Village Environment'
card=json.loads(Path(f'D:/GameAssets/catalog/cards/{pack}.json').read_text(encoding='utf-8'))
pattern=r'SM_(WoodenCrate|Candle|Bowl01|Bowl02|Carafe|Shelf|PotStand|Sack03|WoodenTub|Axe|Plank01|GrindStone|Anvil|LogPillar01|FenceShort|Bucket|Rope01|Rope02|FirePit|Log|Bench)'
if len(sys.argv)>3:pattern=sys.argv[3]
index=ls.items(); groups={}
for a in card['assets']:
 if re.fullmatch(pattern,a['name']):
  it=index['by_id'][a['id']];groups.setdefault(Path(index['pkgs'][it['pkg']]),set()).add(it['guid'])
stage=Path('_h2_import_sequential');stage.mkdir(exist_ok=True)
for pkg,roots in groups.items():
 refs={};paths={};metas={}
 print('Indexing',pkg.name,'roots',len(roots),flush=True)
 with gzip.open(pkg,'rb') as gz, tarfile.open(fileobj=gz,mode='r|') as t:
  for m in t:
   pieces=m.name.strip('./').split('/')
   if len(pieces)!=2 or not m.isfile():continue
   guid,kind=pieces
   if kind=='pathname':paths[guid]=t.extractfile(m).read().decode('utf-8').splitlines()[0].strip()
   elif kind=='asset.meta':metas[guid]=t.extractfile(m).read()
   elif kind=='asset' and m.size<2000000:
    data=t.extractfile(m).read()
    if b'%YAML' in data[:64]:refs[guid]={x.decode() for x in re.findall(rb'guid: ?([0-9a-f]{32})',data)}
 for guid,data in metas.items():refs.setdefault(guid,set()).update(x.decode() for x in re.findall(rb'guid: ?([0-9a-f]{32})',data))
 # Unity has already converted the legacy binary prefabs to text in this project.
 dest=Path(sys.argv[2] if len(sys.argv)>2 else 'Assets/_Game/Art/Hub/Kit/NordicH2')
 for guid,source in paths.items():
  pieces=Path(source[7:]).parts
  target=dest.joinpath(*(pieces[1:] if len(pieces)>1 else pieces))
  if target.suffix in ('.prefab','.mat','.asset') and target.exists():
   refs.setdefault(guid,set()).update(x.decode() for x in re.findall(rb'guid: ?([0-9a-f]{32})',target.read_bytes()))
 wanted=set(roots);pending=list(roots)
 while pending:
  for ref in refs.get(pending.pop(),set()):
   if ref in paths and ref not in wanted:wanted.add(ref);pending.append(ref)
 outputs={}
 for guid in wanted:
  path=paths.get(guid,'').split('\n')[0]
  if not path.startswith('Assets/'):continue
  parts=Path(path[7:]).parts
  if '..' in parts:raise RuntimeError('Unsafe package path')
  out=stage.joinpath(*(parts[1:] if len(parts)>1 else parts));out.parent.mkdir(parents=True,exist_ok=True);outputs[guid]=out
  if guid in metas:Path(str(out)+'.meta').write_bytes(metas[guid])
 print('Extracting',len(outputs),'assets sequentially',flush=True)
 with gzip.open(pkg,'rb') as gz, tarfile.open(fileobj=gz,mode='r|') as t:
  for m in t:
   pieces=m.name.strip('./').split('/')
   if len(pieces)==2 and pieces[1]=='asset' and pieces[0] in outputs:
    with t.extractfile(m) as src,outputs[pieces[0]].open('wb') as dst:shutil.copyfileobj(src,dst)
final=Path(sys.argv[2] if len(sys.argv)>2 else 'Assets/_Game/Art/Hub/Kit/NordicH2')
if final.exists():
 for f in stage.rglob('*'):
  if f.is_file():
   target=final/f.relative_to(stage)
   if not target.exists():target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,target)
else:shutil.move(str(stage),str(final))
print('Imported',len(outputs),'assets',flush=True)

