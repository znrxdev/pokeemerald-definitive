from pathlib import Path
import os,argparse,json,re,shutil,sys
from datetime import datetime

parser=argparse.ArgumentParser(description='Canonical safe build/validation/export. No historical generator or C execution.')
parser.add_argument('command',choices=['build','test','export','verify'])
parser.add_argument('--run-id',default=datetime.now().strftime('%Y%m%d-%H%M%S'))
parser.add_argument('--attempt',default='primary',help='New export identity; preserves earlier attempts')
parser.add_argument('--no-portable-copy',action='store_true',help='Validate the export in place; do not duplicate the self-contained payload')
args=parser.parse_args()
if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9._-]{0,39}',args.run_id):raise ValueError('Invalid run-id; maximum 40 chars for Windows path limits')
if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9._-]{0,11}',args.attempt):raise ValueError('Invalid attempt identity')
game=Path(__file__).resolve().parents[1]
task='057' if args.run_id.startswith('move-057') else '054' if args.run_id.startswith('warp-054') else '052' if args.run_id.startswith('event-052') else '051'
area='EMERALD-GODOT-COORDINATE-EVENT-MOVEMENT-CONTINUATION-057' if task=='057' else 'EMERALD-HOENN-INTERIORS-WARP-IMPLEMENTATION-054' if task=='054' else 'EMERALD-GODOT-EVENT-LIFECYCLE-INTEGRATION-052' if task=='052' else 'EMERALD-GODOT-CANONICAL-PROMOTION-051'
os.environ['EMERALD_RUN_DIR']=str(game.parent/'evidence'/area/args.run_id)
from workflow import *
OUT.mkdir(parents=True,exist_ok=True)
if args.command=='build':
 chain=toolchain()
 run(['dotnet','build',ROOT/'PokemonEmeraldDefinitive.slnx','-c','Debug'],'build-solution')
 run(['dotnet','build',ROOT/'src/Emerald.Godot/Emerald.Godot.sln','-c','Debug'],'build-godot-effective-solution')
 run([chain['godot'],'--headless','--path',ROOT/'src/Emerald.Godot','--editor','--import'],'godot-import')
 # Existing imported TileMaps are compiled resources; no map/source regeneration needed for a normal build.
 dump('build-result.json',dict(status='PASS',solution=str(ROOT/'PokemonEmeraldDefinitive.slnx'),godot_solution=str(ROOT/'src/Emerald.Godot/Emerald.Godot.sln'),toolchain=chain))
elif args.command=='test':
 run(['dotnet','test',ROOT/'tests/Emerald.Core.Tests/Emerald.Core.Tests.csproj','--no-build','--logger','trx;LogFileName=core.trx','--results-directory',OUT/'regression/core'],'test-core')
 (OUT/'regression').mkdir(exist_ok=True)
 run(['dotnet','run','--no-build','--project',ROOT/'tests/Emerald.MapImport.Tests/Emerald.MapImport.Tests.csproj','--',ROOT/'content/original',OUT/'regression/importer.json'],'test-importer')
 run(['dotnet','run','--no-build','--project',ROOT/'tests/Emerald.Poc.Tests/Emerald.Poc.Tests.csproj','--',OUT/'regression/poc.json'],'test-poc')
 run(['dotnet','run','--no-build','--project',ROOT/'tests/Emerald.Traversal.Tests/Emerald.Traversal.Tests.csproj','--',ROOT,OUT/'headless'],'test-traversal')
 golden=json.loads(read(ROOT/'tests/fixtures/promotion-049-replay.json'));actual=json.loads(read(OUT/'headless/replay.json'))
 checks={k:golden[k]==actual[k]for k in ['frames','signals','checkpoints','final']}
 if not all(checks.values()):raise AssertionError(checks)
 dump('logical-049-equivalence.json',dict(status='PASS',checks=checks,ticks=len(actual['frames']),steps=actual['final']['CompletedSteps'],transitions=actual['final']['Transitions']))
 if task in ['052','054','057']:run(['dotnet','run','--no-build','--project',ROOT/'tests/Emerald.Events.Tests/Emerald.Events.Tests.csproj','--',ROOT,OUT/'events-headless'],'test-events')
 if task in ['054','057']:run(['dotnet','run','--no-build','--project',ROOT/'tests/Emerald.Warps.Tests/Emerald.Warps.Tests.csproj','--',ROOT,OUT/'warps-headless'],'test-warps')
 if task=='057':run(['dotnet','run','--no-build','--project',ROOT/'tests/Emerald.Movement.Tests/Emerald.Movement.Tests.csproj','--',ROOT,OUT/'movement-headless'],'test-movement')
elif args.command=='export':
 chain=toolchain();release=within(CSHARP/'releases'/task/(args.run_id+'-'+args.attempt),CSHARP/'releases')
 longest=release/'data_Emerald.Godot_windows_x86_64/System.Runtime.InteropServices.RuntimeInformation.dll'
 if os.name=='nt' and len(str(longest))>=250:raise ValueError('Use a shorter run-id/attempt: exported DLL paths must stay below 250 chars')
 if release.exists():raise FileExistsError('Preserve prior exports; use a new run-id')
 release.mkdir(parents=True)
 preset=ROOT/'src/Emerald.Godot/export_presets.cfg';original=preset.read_bytes();text=original.decode('utf-8-sig')
 for key,path in [('debug',chain['debug_template']),('release',chain['release_template'])]:
  text=re.sub(r'custom_template/'+key+r'="[^"]*"',lambda _:f'custom_template/{key}="{Path(path).as_posix()}"',text)
 (OUT/'export-effective-presets.cfg').write_text(text,encoding='utf-8')
 try:
  preset.write_text(text,encoding='utf-8')
  run([chain['godot'],'--headless','--path',ROOT/'src/Emerald.Godot','--editor','--import'],'export-import-'+args.attempt)
  exe=release/('EmeraldDefinitive'+task+'.exe')
  run([chain['godot'],'--headless','--path',ROOT/'src/Emerald.Godot','--export-release','Windows x64',exe],'export-windows-x64-'+args.attempt,timeout=300)
 finally:preset.write_bytes(original)
 if not exe.is_file() or not exe.with_suffix('.pck').is_file() or not list(release.glob('data_*/*.runtimeconfig.json')):raise RuntimeError('Export incomplete')
 shutil.copytree(ROOT/'docs/licenses',release/'licenses')
 base=release
 if not args.no_portable_copy:
  base=Path(os.environ.get('LOCALAPPDATA',str(Path.home()/'AppData/Local')))/'EmeraldDefinitive/portable-checks'/(args.run_id+'-'+args.attempt)
  if base.exists():raise FileExistsError('Portable folder exists; preserve it')
  shutil.copytree(release,base)
  if (base/'project.godot').exists() or list(base.rglob('*.cs')):raise AssertionError('Portable copy contains development sources')
  dump('portable-copy.json',dict(exe=str(base/exe.name),directory=str(base),source=str(release),contains_source=False,files=[dict(relative=p.relative_to(base).as_posix(),bytes=p.stat().st_size,sha256=sha(p))for p in sorted(base.rglob('*'))if p.is_file()]))
 dump('export-result.json',dict(status='PASS_BUILD_ONLY',exe=str(exe),preset_restored=preset.read_bytes()==original,files=len([p for p in release.rglob('*')if p.is_file()]),runtime_validation='PENDING; execute run-runtime.ps1 and verify'))
 print('EXPORTED',exe,'PORTABLE',base,flush=True)
elif args.command=='verify':
 if task=='057':from verify_movement057 import verify
 elif task=='054':from verify_interiors054 import verify
 elif task=='052':from verify_events import verify
 else:from verify_promotion import verify
 verify()
