from pathlib import Path
import os,json,subprocess,time,sys,hashlib
WORK=Path(__file__).resolve().parents[1]
CONTEXT=json.loads((WORK/'context.json').read_text())
def environment():
 e=os.environ.copy();local=WORK/'work';local.mkdir(exist_ok=True)
 for key,folder in [('DOTNET_CLI_HOME','home'),('NUGET_PACKAGES','packages'),('TEMP','tmp'),('TMP','tmp'),('APPDATA','appdata'),('LOCALAPPDATA','localappdata')]:
  p=Path(CONTEXT['PriorWorkspace'])/'work/packages' if key=='NUGET_PACKAGES' else local/folder;p.mkdir(exist_ok=True);e[key]=str(p)
 e.update(DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1',MSBUILDDISABLENODEREUSE='1',PYTHONDONTWRITEBYTECODE='1',PYTHONUTF8='1');return e
def run(label,args,where=None,timeout=600,graphic=False):
 dest=WORK/'evidence'/label;assert not dest.with_suffix('.json').exists(),label
 start=time.perf_counter()
 if graphic:
  import isolated_desktop067
  r=isolated_desktop067.run_isolated(args,str(where or WORK/'game'),environment(),timeout,dest)
  data={"returncode":r.returncode,"stdout":r.stdout,"stderr":r.stderr,"window_isolation":{"desktop":r.desktop,"switched":False,"fallback":False}}
 else:
  p=subprocess.run(args,cwd=where or WORK/'game',env=environment(),stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,encoding='utf-8',errors='replace',timeout=timeout,creationflags=0x08000000)
  dest.with_suffix('.log').write_text(p.stdout,encoding='utf-8');data={'returncode':p.returncode,'output':str(dest.with_suffix('.log'))}
 data.update(label=label,args=args,cwd=str(where or WORK/'game'),elapsed_seconds=time.perf_counter()-start)
 receipt=dest.with_suffix('.json')
 with receipt.open('x',encoding='utf-8') as f:f.write(json.dumps(data,indent=2,default=str))
 print(json.dumps(data,indent=2,default=str),flush=True);return data
if __name__=='__main__':
 label=sys.argv[1];r=run(label,sys.argv[2:]);sys.exit(r.get('returncode',r.get('exit_code',1)))
