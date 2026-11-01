from workflow import *
from independent_movement057 import source_oracle
import xml.etree.ElementTree as ET
AREA='EMERALD-GODOT-COORDINATE-EVENT-MOVEMENT-CONTINUATION-057'
def data(p):return json.loads(read(p))
def verify():
 result=dict(status='RUNTIME_VERIFIED',scope='Bounded source-authentic coordinate event; logical tick + actual Godot input, not autonomous campaign')
 assert len(ET.parse(OUT/'regression/core/core.trx').findall('.//{*}UnitTestResult'))==31
 assert len(data(OUT/'regression/importer.json')['checks'])==34 and not data(OUT/'regression/importer.json')['failures']
 assert len(data(OUT/'regression/poc.json')['checks'])==107 and data(OUT/'regression/poc.json')['status']=='PASS'
 for folder,key,n in [('headless','tests',52),('events-headless','scenarios',37),('warps-headless','scenarios',59),('movement-headless','scenarios',47)]:
  t=data(OUT/folder/'tests.json');assert t[key]==n and t['failures']==0
 result['headless_counts']=dict(core=31,mapimport=34,poc=107,traversal=52,events052=37,warps054=59,movement057=47,historical444='NOT_TESTED')
 expected=data(OUT/'movement-headless/movement-replay.json');result['movement_runtime']=[]
 for folder in ['movement-editor-60','movement-editor-30','movement-portable-60']:
  actual=data(OUT/folder/'movement-replay.json');assert len(actual['frames'])==280
  assert all(actual[k]==expected[k]for k in ['frames','signals','movement_signals','final']),folder
  assert data(OUT/folder/'launch.json')['exit_code']==0
  assert 'ERROR:'not in read(OUT/folder/'stdout.log')+read(OUT/folder/'stderr.log')
  oracle=source_oracle(actual,folder);result['movement_runtime'].append(dict(folder=folder,exact_headless=True,source_oracle=oracle))
 result['regressions']=[]
 for stem,expected_file,keys in [
  ('traversal',ROOT/'tests/fixtures/promotion-049-replay.json',['frames','signals','checkpoints','final']),
  ('events',OUT/'events-headless/event-replay.json',['frames','signals','final']),
  ('interiors',CSHARP/'evidence/EMERALD-HOENN-INTERIORS-WARP-IMPLEMENTATION-054/warp-054-final/warps-headless/headless-replay.json',['frames','signals','final'])]:
  golden=data(expected_file)
  if stem=='interiors':
   current=data(OUT/'warps-headless/headless-replay.json');assert all(current[k]==golden[k]for k in keys)
  for suffix in ['editor-60','portable-60']:
   folder=stem+'-'+suffix;name='replay.json'if stem=='traversal'else'event-replay.json'if stem=='events'else'interior-replay.json';actual=data(OUT/folder/name)
   if stem=='interiors':
    assert len(actual['frames'])==len(golden['frames'])==3931
    assert all(all(a[k]==b[k]for k in ['world','warp','events','actors'])for a,b in zip(actual['frames'],golden['frames']))
    assert actual['signals']==golden['signals'] and actual['final']==golden['final']
   else:assert all(actual[k]==golden[k]for k in keys),folder
   result['regressions'].append(dict(folder=folder,frames=len(actual['frames']),exact=True))
 result['static_backgrounds']=[]
 for folder in ['oracle','oracle-portable']:
  oracle=data(OUT/folder/'comparison.json');assert len(oracle['maps'])==7 and all(m['mismatches']==0 for m in oracle['maps'])
  result['static_backgrounds'].append(dict(folder=folder,maps=7,pixels=sum(m['pixels']for m in oracle['maps']),mismatches=0))
 baseline=data(CSHARP/'evidence'/AREA/'baseline.json');allow=data(CSHARP/'evidence'/AREA/'edit-allowlist.json')['existing']
 changed=[];missing=[]
 for item in baseline['canonical']:
  p=Path(item['path'])
  if not p.is_file():missing.append(item['relative'])
  elif sha(p)!=item['sha256']:changed.append(item['relative'])
 assert not missing and all(p in allow for p in changed),(missing,changed)
 for path,checksum in baseline['protected'].items():assert Path(path).is_file()and sha(path)==checksum,path
 for path,checksum in baseline['assets'].items():assert Path(path).is_file()and sha(path)==checksum,path
 for witness in data(CSHARP/'evidence'/AREA/'selected-source-witnesses.json').values():assert sha(CSHARP.parent/'work/pokeemerald-expansion'/witness['path'])==witness['sha256']
 result['protection']=dict(recoverable_baseline=len(baseline['canonical']),protected_paths=len(baseline['protected']),assets_unchanged=len(baseline['assets']),mismatches=0,allowed_modified_files=changed,
  scope='Registered historical paths including complete054outputs; no Forge access or full-disk audit')
 export=data(OUT/'export-result.json');assert export['preset_restored']
 copy=data(OUT/'portable-copy.json');release=Path(copy['source'])
 for item in copy['files']:assert sha(release/item['relative'])==item['sha256']
 result['release']=dict(exe=str(release/'EmeraldDefinitive057.exe'),external_copy=copy['directory'],runtime_bytes_match=True,different_machine='NOT_TESTED')
 dump('verification057.json',result);print(json.dumps(result,ensure_ascii=False,indent=2))
