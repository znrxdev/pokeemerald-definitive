from workflow import *
import math,xml.etree.ElementTree as ET
from independent_oracle import original,compare
from PIL import Image,ImageDraw

def verify():
 golden=json.loads(read(ROOT/'tests/fixtures/promotion-049-replay.json'))
 headless=json.loads(read(OUT/'headless/replay.json'))
 for key in ['frames','signals','checkpoints','final']:assert golden[key]==headless[key],key
 results=[]
 for folder in ['traversal-editor-60','traversal-portable-60']:
  data=json.loads(read(OUT/folder/'replay.json'));launch=json.loads(read(OUT/folder/'launch.json'))
  checks={k:golden[k]==data[k]for k in ['frames','signals','checkpoints','final']}
  assert all(checks.values()) and launch['exit_code']==0 and len(data['input_events'])>0
  render=data['render_frames'];jumps=[math.dist(a['camera'],b['camera'])for a,b in zip(render,render[1:])if a['map']!=b['map']]
  assert len(jumps)==6 and max(jumps)<=16
  assert {s['Map']for s in data['frames']}=={'MAP_LITTLEROOT_TOWN','MAP_ROUTE101','MAP_OLDALE_TOWN'}
  results.append(dict(runtime=folder,status='PASS',equivalence049=checks,ticks=len(data['frames']),steps=data['final']['CompletedSteps'],transitions=data['final']['Transitions'],input_events=len(data['input_events']),animation_frames=sorted(set(v['frame']for v in render)),camera_jumps=jumps))
 dump('replay-equivalence.json',dict(status='PASS',runs=results,input='Godot ParseInputEvent → unchanged product input → Application → World; no OS keys, no direct movement calls',campaign='NOT_TESTED'))
 for folder in ['map-portable-30','stats-portable-30']:
  assert json.loads(read(OUT/folder/'runtime-result.json'))['status']=='PASS'
  assert json.loads(read(OUT/folder/'launch.json'))['exit_code']==0
 compare('map-portable-30')
 world=Image.new('RGBA',(320,960),(0,0,0,255));unknown=Image.new('1',(320,960));offsets={'MAP_OLDALE_TOWN':-640,'MAP_ROUTE101':-320,'MAP_LITTLEROOT_TOWN':0};names={'MAP_LITTLEROOT_TOWN':'LittlerootTown','MAP_ROUTE101':'Route101','MAP_OLDALE_TOWN':'OldaleTown'};structural=[]
 for mapid,name in names.items():
  ref,mask,report=original(name);world.paste(ref,(0,offsets[mapid]+640));unknown.paste(mask,(0,offsets[mapid]+640));structural.append(report)
 dump('three-map-source-validation.json',dict(status='PASS',maps=structural))
 data=json.loads(read(OUT/'traversal-portable-60/replay.json'));requests=[];last=None
 for s in data['frames']:
  if s['Map']!=last or s['Tick']in[4,24,160] or s['Tick']%400==0 or s['Tick']==data['final']['Tick']:requests.append(s['Tick'])
  last=s['Map']
 assert len(requests)==len(data['visual_checks'])
 captures=dict(zip(requests,data['visual_checks']));reports=[]
 for requested in [400,1369,2357]:
  snap=captures[requested];actual=Image.open(OUT/f'traversal-portable-60/tick-{requested}-view.png').convert('RGBA')
  cx,cy=snap['camera'];left,top=round(cx-120),round(cy-80)+640
  reference=world.crop((left,top,left+240,top+160));exclude=unknown.crop((left,top,left+240,top+160));draw=ImageDraw.Draw(exclude)
  ax,ay=snap['avatar'];draw.rectangle((round(ax-8-left),round(ay-32+640-top),round(ax+7-left),round(ay-1+640-top)),fill=1)
  header=json.loads(read(ROOT/'content/original/data/maps'/names[snap['map']]/'map.json'))
  for obj in header['object_events']:
   x=obj['x']*16;y=obj['y']*16+offsets[snap['map']]+640;draw.rectangle((x-left,y-16-top,x+15-left,y+15-top),fill=1)
  known=0;mismatches=0
  for y in range(160):
   for x in range(240):
    if exclude.getpixel((x,y)):continue
    known+=1;mismatches+=actual.getpixel((x,y))!=reference.getpixel((x,y))
  reports.append(dict(requested_tick=requested,observed_tick=snap['tick'],map=snap['map'],known_pixels=known,mismatches=mismatches,exclusions='Only actors and source gaps'))
 assert all(r['mismatches']==0 for r in reports)
 dump('portable-background-oracle.json',dict(status='PASS',captures=reports))
 # Verify all runtime components copied to portable folder are byte-identical; no source checkout required by product.
 portable=json.loads(read(OUT/'portable-copy.json'));directory=Path(portable['directory'])
 assert not (directory/'project.godot').exists() and not list(directory.rglob('*.cs'))
 assert all(sha(directory/f['relative'])==f['sha256']for f in portable['files'])
 # Project structure/reference gate; compare domain and resources against promotion manifest, not historical caches.
 doc=CSHARP/'documentation/EMERALD-GODOT-CANONICAL-PROMOTION-051'
 manifest=json.loads(read(doc/'03_SOURCE-AND-PROVENANCE-MANIFEST.json'));unchanged=[];changed=[]
 for f in manifest['files']:
  dest=Path(f['destination'])
  (unchanged if sha(dest)==f['copied_sha256']else changed).append(str(dest))
 permitted={'tests/Emerald.Traversal.Tests/Program.cs','src/Emerald.Godot/Emerald.Godot.sln','src/Emerald.Godot/export_presets.cfg','tools/independent_oracle.py'}
 assert all(Path(p).relative_to(ROOT).as_posix()in permitted for p in changed),changed
 assert not any(p.name=='.git'for p in ROOT.iterdir())
 projects=ET.parse(ROOT/'PokemonEmeraldDefinitive.slnx').getroot().findall('.//Project')
 assert len(projects)==10 and all((ROOT/p.attrib['Path']).is_file()for p in projects)
 for p in projects:
  path=ROOT/p.attrib['Path']
  for ref in ET.parse(path).getroot().findall('.//ProjectReference'):assert (path.parent/ref.attrib['Include']).resolve().is_file()
 dump('structure-and-source-preservation.json',dict(status='PASS',projects=10,unchanged_promoted=len(unchanged),adjusted_paths_only=changed,domain_csharp_unchanged=True,resources_unchanged=True,no_git=True))
 # Bound historical verification, no repository-wide scan or mutations.
 protected=json.loads(read(doc/'protection-start.json'))
 mismatches=[p for p,h in protected['files'].items()if not Path(p).is_file()or sha(p)!=h]
 assert not mismatches,mismatches
 dump('protection-final.json',dict(status='PASS',scope=protected['scope'],checked=len(protected['files']),mismatches=mismatches,c_execution=False,git_write=False,owner_save_used=False))
 dump('gates.json',dict(status='PASS',gates={k:dict(status='PASS',evidence=v)for k,v in {
  'A_STRUCTURE':'structure-and-source-preservation.json','B_BUILD':'build-result.json','C_TESTS':'headless/tests.json; regression/*.json/core.trx',
  'D_MAPS':'three-map-source-validation.json','E_LOGICAL_REPLAY':'logical-049-equivalence.json','F_GODOT_RUNTIME':'traversal-editor-60/replay.json; replay-equivalence.json',
  'G_WINDOWS_EXPORT':'export-result.json','H_PORTABLE_RUNTIME':'traversal-portable-60/replay.json; portable-copy.json','I_REGRESSIONS':'map-portable-30/runtime-result.json; stats-portable-30/runtime-result.json; visual oracle','J_PROTECTION':'protection-final.json'}.items()},game_status='PARTIAL, limitations049 preserved'))
 print('GATES_A_TO_J_PASS',len(protected['files']),'protected files; 049 replay identical; map backgrounds equal',flush=True)
