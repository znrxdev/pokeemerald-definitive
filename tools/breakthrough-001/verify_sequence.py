"""Independent SFC arithmetic and literal three-NPC/product checks. No C# oracle calls."""
from pathlib import Path
import argparse,json,hashlib
from run import WORK
MASK=0xffffffff
def draw(s):
 a,b,c,n,stream=s;v=(a+b+n)&MASK
 return v,(b^(b>>9),(c*9)&MASK,(v+((c<<21)|(c>>11)))&MASK,(n+stream)&MASK,stream)
def seeded(seed):
 s=(0,0,seed,1,1)
 for _ in range(16):_,s=draw(s)
 return s
def state(s):return dict(zip(('A','B','C','Counter','Stream'),s))
def check(label,private,output):
 first=json.loads((WORK/f'evidence/{label}-write/breakthrough-result.json').read_text())
 second=json.loads((WORK/f'evidence/{label}-read/breakthrough-result.json').read_text())
 assert first['status']==second['status']=='PASS' and first['processId']!=second['processId']
 assert first['contract']==second['contract']=='eed-trainer-semantic-v1' and not first['nativeAbiCertified']
 assert first['identity']==second['identity']=={'OriginalTrainerId':3863703230}
 assert first['origin']==2 and second['origin']==4 and first['fingerprint']==second['fingerprint']
 assert first['state']==second['state'] and first['random']==second['random']
 assert first['partyResetBetweenTrainers']==False and first['walkedBetweenOriginalNpcs']
 rows=[o for o in first['observations'] if o['kind']=='WorldReturn']
 assert [(o['trainer'],o['money'],o['world']['X'],o['world']['Y']) for o in rows]==[
  ('TRAINER_RICK',64,25,16),('TRAINER_ALLEN',112,19,5),('TRAINER_TIANA',176,8,8)]
 allturns=[o for o in first['observations'] if o['kind']=='Turn'];assert len(allturns) in (9,12)
 ray=allturns[0]['turn']['Player']['Move']==109
 assert len(allturns)==(12 if ray else 9)
 vectors={v['Symbol']:v for v in json.loads((WORK/'evidence/semantic-oracles-v1.json').read_text())['Vectors']}
 rng=seeded(1)
 for _ in range(2):_,rng=draw(rng)
 for symbol in ['TRAINER_RICK','TRAINER_ALLEN','TRAINER_TIANA']:
  group=[o for o in allturns if o['trainer']==symbol];assert len(group)==(4 if ray else 3)
  trace=group[0]['generation'];v=vectors[symbol]
  assert trace['ProfileCrc32']==v['Crc32'] and trace['ProfileSha256']==v['Sha256'] and trace['LocalSeed']==v['Seed']
  assert trace['WorldBefore']==state(rng)
  enemy=[]
  for _ in range(2):value,rng=draw(rng);enemy.append(value)
  assert enemy==trace['EnemyOtidDraws'] and state(rng)==trace['WorldAfter']
  assert [m['Personality'] for m in group[0]['enemyBefore']['Slots'][:2]]==v['Personality']
  carry=False
  for o in group:
   assert o['before']==state(rng);t=o['turn'];p=t['Player'];foe=t['Opponent']
   _,rng=draw(rng) # explicit edition uniform best-choice draw
   if not carry:_,rng=draw(rng) # source turn tie table
   carry=False
   for _ in range(2):_,rng=draw(rng) # unconditional QuickDraw setup per actor, no held item parameters
   if p['Move']==109:
    value,rng=draw(rng);duration=2+4*(value>>16)//65536
    effect=p['SecondaryEffects'][0];assert effect['Applied'] and effect['Kind']==9 and effect['ResultingStage']==duration
   if p.get('Critical'):
    critical=p['Critical'];assert critical['Before']==state(rng)
    value,rng=draw(rng);assert critical['Sample']==value>>16 and critical['After']==state(rng)
    if not ray:assert critical['Stage']==2 and critical['Denominator']==2
    value,rng=draw(rng);assert p['Damage']['RollPercent']==100-16*(value>>16)//65536
    survival=p.get('Survival')
    if survival:
     assert survival['Before']==state(rng);value,rng=draw(rng);assert survival['Sample']==value>>16 and survival['After']==state(rng)
   for contact in p.get('ContactReactions') or []:
    if contact.get('Before') is not None:
     assert contact['Before']==state(rng)
     count=contact['After']['Counter']-contact['Before']['Counter'];assert count in (0,1,2)
     for _ in range(count):_,rng=draw(rng)
     assert contact['After']==state(rng)
   if p['Move']==109:
    value,rng=draw(rng);selfhit=100*(value>>16)//65536>=67
    assert selfhit==foe.get('PreventedByConfusion',False)
   if foe.get('Critical'):
    critical=foe['Critical'];assert critical['Before']==state(rng);value,rng=draw(rng)
    assert critical['Sample']==value>>16 and critical['After']==state(rng)
    value,rng=draw(rng);assert foe['Damage']['RollPercent']==100-16*(value>>16)//65536
   for contact in foe.get('ContactReactions') or []:
    if contact.get('Before') is not None:
     assert contact['Before']==state(rng)
     count=contact['After']['Counter']-contact['Before']['Counter'];assert count in (0,1,2)
     for _ in range(count):_,rng=draw(rng)
     assert contact['After']==state(rng)
   if t['Status']==0:
    _,rng=draw(rng);carry=True
   assert state(rng)==o['after'],(symbol,p['Move'],state(rng),o['after'])
  assert state(rng)==next(o['random'] for o in rows if o['trainer']==symbol)
 assert state(rng)==first['random'];next_draw,_=draw(rng)
 save=Path(private)/'gamesave-v1.json';raw=save.read_bytes();envelope=json.loads(raw)
 assert envelope['schemaVersion']==2 and envelope['compatibility']=='canonical-domain-v2-player-identity-v1'
 assert envelope['state']['playerIdentity']=={'originalTrainerId':3863703230}
 assert hashlib.sha256(raw).hexdigest().upper()==first['saveSha256']==second['saveSha256']
 domain=envelope['state']['domain'];assert domain['money']==176 and len(domain['world']['rewardLedger'])==3
 player=domain['party'][0];assert player['personality']==100
 assert [(m['id'],m['pp']) for m in player['moves']]==([(109,4),(98,24)] if ray else [(116,27),(453,14)])
 report=dict(Status='PASS',Contract='Edition semantic-v1, not native ABI',Kind='directed runtime, not autonomous gameplay',
  Label=label,ProcessA=first['processId'],ProcessB=second['processId'],OriginalTrainers=3,DefeatedMembers=6,
  SourceSpecies=[265,263,276,285],Turns=len(allturns),PlayerSpecies=player['species'],PlayerOtid=3863703230,
  Money=176,PartyAndRngNeverResetBetweenNpcs=True,SaveSha256=first['saveSha256'],FinalRandom=state(rng),NextRandom=next_draw,
  IndependentSemanticAndSfcChecks=True,NativeAiPrefixCertified=False,AutonomousGameplay='NOT_TESTED')
 target=Path(output);assert not target.exists();target.write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('--label',required=True);p.add_argument('--private',required=True);p.add_argument('--output',required=True);a=p.parse_args();check(a.label,a.private,a.output)
