from pathlib import Path
import argparse,sys,json,hashlib,base64
from run import run,WORK,CONTEXT
parser=argparse.ArgumentParser()
parser.add_argument('--kind',choices=['godot','windows'],required=True)
parser.add_argument('--label',required=True)
parser.add_argument('--project-root')
parser.add_argument('--exe')
a=parser.parse_args()
game=Path(a.project_root or WORK/'game')
private=WORK/'private-saves'/a.label;private.mkdir()
receipts=[]
for phase,fps in [('write',30),('read',60)]:
 label=a.label+'-'+phase;out=WORK/'evidence'/label;out.mkdir()
 prefix=[CONTEXT['Godot'],'--path',str(game/'src/Emerald.Godot')] if a.kind=='godot' else [str(Path(a.exe).resolve())]
 result=run(label,[*prefix,'--max-fps',str(fps),'--','--gamesave-proof='+phase,'--save-dir='+str(private),'--evidence-dir='+str(out)],where=game,timeout=60,graphic=True)
 assert result['returncode']==0,label
 assert result['window_isolation']['switched']==False and result['window_isolation']['fallback']==False
 receipts.append(json.loads((out/'gamesave-result.json').read_text()))
first,second=receipts
assert first['processId']!=second['processId']
assert first['persistentFingerprint']==second['persistentFingerprint']
assert first['saveSha256']==second['saveSha256']
assert first['battleSeenInThisProcess'] and not second['battleSeenInThisProcess']
save=private/'gamesave-v1.json';data=json.loads(save.read_text());s=data['state'];p=s['party'][0];rng=s['worldRandom']
# Literal source transcript and direct SFC32 arithmetic, independent of the C# serializer/engine.
assert data['schemaVersion']==1 and data['format']=='EmeraldDefinitive.GameSave'
assert s['money']==64 and p['personality']==100 and p['species']==252 and p['level']==30 and p['hp']==73
assert p['experience']==21772 and p['moves']==[{'id':98,'pp':28,'maxPp':30}] and p['eVs']==[2,0,0,0,0,0]
assert list(base64.b64decode(p['iVs']))==[31]*6
assert s['world']['map']=='MAP_ROUTE102' and (s['world']['x'],s['world']['y'])==(25,16)
assert s['world']['rewardLedger']==['trainer:FLAG_NATIVE_BIT_1895'] and 'FLAG_NATIVE_BIT_1895' in s['world']['flags']
assert rng=={'a':1939708072,'b':1841409568,'c':119490306,'counter':29,'stream':1}
assert (rng['a']+rng['b']+rng['counter'])&0xffffffff==3781117669
assert hashlib.sha256(save.read_bytes()).hexdigest().upper()==first['saveSha256']
report=dict(Status='PASS',Kind=a.kind,ProcessA=first['processId'],ProcessB=second['processId'],SequentialFullyExitedProcesses=True,NoBattleInProcessB=True,SamePersistentFingerprint=first['persistentFingerprint'],SaveSha256=first['saveSha256'],Save=str(save),Bytes=save.stat().st_size,SchemaVersion=1,IndependentLiteralAndNextDrawChecks=True,Stages=[a.label+'-write',a.label+'-read'])
(WORK/'evidence'/(a.label+'-cross-process.json')).write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
