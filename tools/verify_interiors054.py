from workflow import *
import xml.etree.ElementTree as ET

AREA='EMERALD-HOENN-INTERIORS-WARP-IMPLEMENTATION-054'
def data(p):return json.loads(read(p))
def verify():
 report={"status":"RUNTIME_VERIFIED","runtime":[],"regressions":[],"scope":"Input replay within real Godot; not physical owner testing or autonomous campaign"}
 tests=data(OUT/'warps-headless/tests.json');assert tests['failures']==0 and tests['scenarios']==59
 report['new_scenarios']=tests['scenarios']
 assert len(ET.parse(OUT/'regression/core/core.trx').findall('.//{*}UnitTestResult'))==31
 assert not data(OUT/'regression/importer.json')['failures'] and len(data(OUT/'regression/importer.json')['checks'])==34
 assert len(data(OUT/'regression/poc.json')['checks'])==107 and data(OUT/'regression/poc.json')['status']=='PASS'
 assert data(OUT/'events-headless/tests.json')['scenarios']==37 and data(OUT/'events-headless/tests.json')['failures']==0
 assert data(OUT/'headless/tests.json')['tests']==52 and data(OUT/'headless/tests.json')['failures']==0
 assert data(OUT/'logical-049-equivalence.json')['status']=='PASS'
 models=[data(ROOT/'src/Emerald.Godot/Imported'/name/'map.json')for name in data(ROOT/'src/Emerald.Godot/WorldMaps.json')]
 map_models={m['Header']['id']:m for m in models}
 expected=data(OUT/'warps-headless/headless-replay.json')
 for folder in ['interiors-editor-60','interiors-editor-30','interiors-portable-60']:
  actual=data(OUT/folder/'interior-replay.json');assert len(actual['frames'])==len(expected['frames'])==3931
  assert actual['signals']==expected['signals'] and actual['final']==expected['final']
  for i,(a,b)in enumerate(zip(expected['frames'],actual['frames'])):
   assert all(a[k]==b[k]for k in ['world','warp','events','actors']),(folder,i)
   ids=[o['Map']+':'+o['LocalId']for o in b['actors']];assert len(ids)==len(set(ids))
   s=b['world']
   if s['Map'] not in ['MAP_LITTLEROOT_TOWN','MAP_ROUTE101','MAP_OLDALE_TOWN'] and s['Phase']=='Idle':
    model=map_models[s['Map']];w=model['Width']*16;h=model['Height']*16
    ax=s['X']*16+8;ay=s['Y']*16+16
    camera=[max(120,min(w-120,ax))if w>=240 else w/2,max(80,min(h-80,ay))if h>=160 else h/2]
    assert b['avatar']==[ax,ay] and b['camera']==camera,(folder,i,b['camera'],camera)
  log=read(OUT/folder/'stdout.log')+read(OUT/folder/'stderr.log');assert 'ERROR:' not in log
  report['runtime'].append(dict(folder=folder,ticks=len(actual['frames']),steps=actual['final']['CompletedSteps'],building_warps=sum(s['Kind']=='WarpCommitted'for s in actual['signals']),edge_connections=2,logical_actor_event_equivalence=True,camera_and_avatar_checks=True))
 golden=data(ROOT/'tests/fixtures/promotion-049-replay.json')
 for folder in ['traversal-editor-60','traversal-portable-60']:
  actual=data(OUT/folder/'replay.json');assert all(actual[k]==golden[k]for k in ['frames','signals','checkpoints','final']);report['regressions'].append(dict(folder=folder,ticks=2357,steps=138,connections=6,exact=True))
 expected_events=data(OUT/'events-headless/event-replay.json')
 for folder in ['events-editor-60','events-portable-60']:
  actual=data(OUT/folder/'event-replay.json');assert all(actual[k]==expected_events[k]for k in ['frames','signals','final']);report['regressions'].append(dict(folder=folder,ticks=463,steps=22,locks=2,releases=2,exact=True))
 for folder in ['oracle','oracle-portable']:
  oracle=data(OUT/folder/'comparison.json');assert len(oracle['maps'])==7 and all(m['mismatches']==0 for m in oracle['maps'])
  report[folder]=dict(maps=7,compared_pixels=sum(m['pixels']for m in oracle['maps']),mismatches=0)
 baseline=data(CSHARP/'evidence'/AREA/'baseline.json');changed=[];missing=[]
 for p,expected_sha in baseline['protected'].items():
  if not Path(p).is_file() or sha(p)!=expected_sha:changed.append(p)
 assert not changed,changed
 allow=data(CSHARP/'evidence'/AREA/'edit-allowlist.json')['existing'];edits=[]
 for item in baseline['canonical']:
  path=Path(item['path'])
  if not path.is_file():missing.append(item['relative'])
  elif sha(path)!=item['sha256']:edits.append(item['relative'])
 assert not missing and all(p in allow for p in edits),(missing,edits)
 for p in sorted((CSHARP/'evidence'/AREA).glob('source-selection-*.json')):
  for f in data(p)['files']:
   assert sha(ROOT/'content/original'/f['path'])==f['sha256'] and sha(CSHARP.parent/'work/pokeemerald-expansion'/f['path'])==f['sha256']
 report['protection']=dict(protected_paths=len(baseline['protected']),mismatches=changed,missing_canonical=missing,allowed_edits=edits,historical_fixture_bytes_unchanged=True,scope='Selected historical hash set inherited051 plus docs/releases052; no claim of whole-disk audit')
 dump('verification054.json',report);print(json.dumps(report,ensure_ascii=False,indent=2))
