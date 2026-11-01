from pathlib import Path
import os,json,hashlib,shutil,subprocess,time,struct

ROOT=Path(__file__).resolve().parents[1]
CSHARP=ROOT.parent
OUT=Path(os.environ.get('EMERALD_RUN_DIR',str(CSHARP/'evidence/EMERALD-GODOT-CANONICAL-PROMOTION-051/manual'))).resolve()
assert (ROOT/'PokemonEmeraldDefinitive.slnx').is_file(),'Resolve tools from the real canonical project'
def within(path,parent):
 path=Path(path).resolve();parent=Path(parent).resolve()
 if not path.is_relative_to(parent):raise ValueError(f'Output outside owned root: {path}')
 return path
within(OUT,CSHARP/'evidence')
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest().upper()
def read(p):return Path(p).read_text(encoding='utf-8-sig')
def dump(name,value):
 p=within(OUT/name,OUT);p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(value,indent=2,ensure_ascii=False),encoding='utf-8')
def environment():
 env=os.environ.copy();env.update(DOTNET_CLI_HOME=os.environ.get('DOTNET_CLI_HOME',str(ROOT/'.local/dotnet')),NUGET_PACKAGES=os.environ.get('NUGET_PACKAGES',str(ROOT/'.local/packages')),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',TEMP=str(ROOT/'.local/tmp'),TMP=str(ROOT/'.local/tmp'),EMERALD_RUN_DIR=str(OUT))
 for name in ['dotnet','packages','tmp']:(ROOT/'.local'/name).mkdir(parents=True,exist_ok=True)
 return env
def run(args,label,cwd=ROOT,timeout=180):
 log=OUT/'logs'/f'{label}.log'
 if log.exists():raise FileExistsError(f'Preserve prior logs; choose a new run-id: {log}')
 start=time.time();p=subprocess.run(list(map(str,args)),cwd=cwd,env=environment(),capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=timeout)
 log.parent.mkdir(parents=True,exist_ok=True);log.write_text(p.stdout+p.stderr,encoding='utf-8')
 dump('commands/'+label+'.json',dict(command=list(map(str,args)),cwd=str(cwd),exit_code=p.returncode,seconds=round(time.time()-start,3),log=str(log)))
 print(label,p.returncode,(p.stdout+p.stderr)[-2200:],flush=True)
 if p.returncode or 'ERROR:' in p.stdout+p.stderr:raise RuntimeError(f'Command failed: {label}; inspect {log}')
 return p
def toolchain():
 data=json.loads(read(ROOT/'config/toolchain.local.json'))
 for key,variable in [('godot','EMERALD_GODOT_EXE'),('debug_template','EMERALD_GODOT_DEBUG_TEMPLATE'),('release_template','EMERALD_GODOT_RELEASE_TEMPLATE')]:
  data[key]=os.environ.get(variable,data[key])
  if not Path(data[key]).is_file():raise FileNotFoundError(f'Register external read-only toolchain {key}: {data[key]}')
 return data

if __name__=='__main__':raise SystemExit('Helper only. Run project.py build/test/export/verify.')
