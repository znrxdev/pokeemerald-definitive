"""Selectively publish a verified staging wave; preserve foreign files and .vs caches."""
from pathlib import Path
import json,subprocess,sys,hashlib
from run import WORK,CONTEXT,run

def git(root,*args):return subprocess.check_output(['git','--no-optional-locks','-C',str(root),*args])
def promote(label,message,base):
    stage=WORK/'game';canon=Path(CONTEXT['Canonical'])
    paths=git(stage,'diff','--name-only',base,'HEAD').decode().splitlines()
    assert paths and all(p.startswith(('src/','tests/','docs/','data/','tools/')) for p in paths)
    foreign=git(canon,'status','--porcelain').decode();assert all(line[3:].startswith('.vs/') for line in foreign.splitlines()),foreign
    oldhead=git(canon,'rev-parse','HEAD').decode().strip();files=[]
    for rel in paths:
        prior=subprocess.run(['git','-C',str(stage),'show',base+':'+rel],stdout=subprocess.PIPE,stderr=subprocess.PIPE)
        target=canon/rel
        if prior.returncode==0:assert target.read_bytes()==prior.stdout,rel
        else:assert not target.exists(),rel
        data=(stage/rel).read_bytes();files.append(dict(Path=rel,Sha256=hashlib.sha256(data).hexdigest()))
    for rel in paths:
        target=canon/rel;target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes((stage/rel).read_bytes())
    for name,args in [('build',['dotnet','build','PokemonEmeraldDefinitive.slnx','--no-restore','-p:UseSharedCompilation=false']),('tests',['dotnet','test','PokemonEmeraldDefinitive.slnx','--no-build','--no-restore','--results-directory',str(WORK/f'evidence/{label}-canonical-tests'),'--logger','trx'])]:
        result=run(label+'-canonical-'+name,args,where=canon);assert result['returncode']==0
    subprocess.run(['git','-C',str(canon),'add','--',*paths],check=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    subprocess.run(['git','-C',str(canon),'commit','-m',message],check=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    newhead=git(canon,'rev-parse','HEAD').decode().strip()
    receipt=dict(Wave=label,CanonicalBefore=oldhead,CanonicalAfter=newhead,StageHead=git(stage,'rev-parse','HEAD').decode().strip(),Files=files,ForeignStatusPreserved=foreign,Status='PROMOTED_BUILD_AND_TEST_PASS',Runtime='See separate wave evidence; no autonomous gameplay certification')
    target=WORK/f'evidence/{label}-promotion.json';assert not target.exists();target.write_text(json.dumps(receipt,indent=2));print(json.dumps(receipt,indent=2))
if __name__=='__main__':promote(sys.argv[1],sys.argv[2],sys.argv[3])
