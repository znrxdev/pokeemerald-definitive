from pathlib import Path
import json,argparse,base64,hashlib
from verify_new_game import step,seeded,unpack

def verify(result,source,output,loaded=None,route103=False):
 d=json.loads(Path(result).read_text());sroot=Path(source);tables=json.loads((sroot/'src/data/wild_encounters.json').read_text())['wild_encounter_groups'][0]['encounters'];maps={r['map']:r['land_mons'] for r in tables if 'land_mons' in r};ids={'SPECIES_POOCHYENA':261,'SPECIES_ZIGZAGOON':263,'SPECIES_WURMPLE':265,'SPECIES_WINGULL':278};held={261:(0,0),263:(28,33),265:(516,459),278:(156,0)};abilities={261:(50,95),263:(53,82),265:(19,0),278:(51,93)};weights=[20,20,10,10,10,10,5,5,4,4,1,1];seen=set();monchecks=[]
 assert d['status']=='PASS' and d['kind']=='NORMAL_UI_DIRECTED_INPUTS_NOT_AUTONOMOUS'
 first=d['observations'][0];trace=first['NewGameTrace'];identity=d['identity']['OriginalTrainerId']
 if trace is not None:
  state=seeded(trace['EntropySeed']);a,state=step(state);b,state=step(state);assert ((b>>16)<<16)|(a>>16)==identity==trace['OriginalTrainerId'];assert state==unpack(trace['AfterIdentity']);assert first['party']['Slots']==[None]*6
 for obs in d['encounters']:
  key=obs['Step'];assert key not in seen;seen.add(key);r=obs['Result'];state=unpack(r['Before'])
  if r['TileRoll'] is not None:
   v,state=step(state);assert (v>>16)%100==r['TileRoll']
  if r['RateRoll'] is not None:
   v,state=step(state);assert (v>>16)%2880==r['RateRoll']
  if r['Opponent'] is not None:
   table=maps[obs['Map']];assert r['RateRoll']<table['encounter_rate']*16
   v,state=step(state);roll=(v>>16)%100;assert roll==r['SlotRoll'];total=0
   for index,weight in enumerate(weights):
    total+=weight
    if roll<total:break
   assert index==r['Slot'];slot=table['mons'][index];v,state=step(state);level=slot['min_level']+(v>>16)%(slot['max_level']-slot['min_level']+1)
   pid,state=step(state);iv,state=step(state);item,state=step(state);itemroll=(item>>16)%100
   mon=r['Opponent'];pokemon=mon['Pokemon'];species=ids[slot['species']];assert pokemon['Species']==species and pokemon['Level']==level and pokemon['Nature']==pid%25 and mon['Personality']==pid and mon['OriginalTrainerId']==identity
   expectedivs=[(iv>>shift)&31 for shift in [0,5,10,16,21,26]];assert [pokemon['IVs'][k] for k in ['Hp','Attack','Defense','Speed','SpecialAttack','SpecialDefense']]==expectedivs
   common,rare=held[species];expecteditem=0 if itemroll<45 else common if itemroll<95 else rare;assert (mon['HeldItem'] or 0)==expecteditem
   firstability,second=abilities[species];assert pokemon['AbilityId']==(second if pid&1 and second else firstability)
   monchecks.append(dict(Map=obs['Map'],Step=key,Species=species,Level=level,Personality=pid,HeldItem=expecteditem,Slot=index))
  assert state==unpack(r['After'])
  if r['Status']==0:assert r['Before']==r['After'] and all(r[k] is None for k in ['TileRoll','RateRoll','SlotRoll','Opponent'])
 returns=[x['Detail'] for x in d['signals'] if x['Kind']=='WildBattleReturned'];assert 'Won'in returns and 'Escaped'in returns
 assert d['state']['Inventory']['Items']==[]
 trainer_report=None
 if route103:
  from verify_route103_runtime import trainer
  trainer_report=trainer(d,sroot)
 else:assert d['state']['Money']==3000 and d['state']['World']['RewardLedger']==[]
 assert len([p for p in d['state']['Party'] if p])==1;assert d['campaign']['PartyOriginalTrainerIds']==[identity,None,None,None,None,None]
 assert d['state']['Party'][0]['Experience']>149
 load_report=None
 if loaded:
  other=json.loads(Path(loaded).read_text());assert d['process']!=other['process']
  for k in ['identity','state','campaign','rng','fingerprint','saveSha256']:assert d[k]==other[k],k
  assert other['loadedFingerprint']==d['fingerprint'];load_report=dict(Process=other['process'],Status='PASS')
 report=dict(Status='PASS',Scope='Source table and independent SFC encounter/helditem prefix; normal UI directed sequence, not native full RNG parity or autonomy',Process=d['process'],Encounters=monchecks,OneAttemptPerLogicalStep=True,MoneyNoTrainerRewards=not route103,Trainer=trainer_report,Returns=returns,SaveSha256=d['saveSha256'],Loaded=load_report,AutonomousGameplay='NOT_TESTED')
 with Path(output).open('x',encoding='utf-8')as f:json.dump(report,f,indent=2)
 print(json.dumps(report,indent=2))
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('result');p.add_argument('source');p.add_argument('output');p.add_argument('--loaded');p.add_argument('--route103',action='store_true');a=p.parse_args();verify(a.result,a.source,a.output,a.loaded,a.route103)
