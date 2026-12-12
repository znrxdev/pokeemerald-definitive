"""Independent native-data literals plus edition semantic-v1 binary/SFC arithmetic.
Does not invoke the C# generator, load generated trainer profiles, or predict Battle outcomes.
"""
from pathlib import Path
import re,json,zlib,hashlib,struct
from verify_new_game import seeded,step,unpack

def trainer(d,source):
 t=d['trainerGeneration'];name=t['TrainerSymbol'];assert t['Contract']=='eed-trainer-semantic-v1'
 # Actual external source bytes are the provenance oracle. A source change
 # changes these hashes and must fail the runtime profile digest comparison.
 inputs=['src/data/trainers.h','include/constants/opponents.h','include/constants/species.h','include/config/battle.h','src/trainer_util.c']
 hashes={rel:hashlib.sha256((source/rel).read_bytes()).hexdigest()for rel in inputs}
 original=(source/'src/data/trainers.h').read_text();start=original.index('['+name+']');block=original[start:original.index('\n    },',start)]
 assert '.partySize = 1' in block and 'TRAINER_PARTY_IVS(0, 0, 0, 0, 0, 0)' in block and '.nature = NATURE_HARDY' in block
 species_name=re.search(r'\.species = (SPECIES_\w+)',block)[1];level=int(re.search(r'\.lvl = (\d+)',block)[1]);assert level==5
 # The rival keeps its semantic identity and uses the Emerald level-five
 # learnsets (gen_3.h). The first elemental moves come after this battle.
 facts={'SPECIES_TREECKO':(252,19,[1,43]),'SPECIES_TORCHIC':(255,19,[10,45]),'SPECIES_MUDKIP':(258,20,[33,45])}
 species,hp,moves=facts[species_name]
 # Numeric symbols are checked against the external frozen source, not the candidate.
 opponents=(source/'include/constants/opponents.h').read_text();trainerid=int(re.search(r'^#define\s+'+name+r'\s+(\d+)',opponents,re.M)[1])
 def text(s):b=s.encode();return struct.pack('<H',len(b))+b
 payload=b'EED.TrainerSeed\0'+struct.pack('<HBH',1,1,trainerid)+text(name)+bytes([1])+struct.pack('<HBBB',species,level,0,0)+bytes(6)+bytes([len(hashes)])
 for rel,h in sorted(hashes.items()):payload+=text(rel)+bytes.fromhex(h)
 crc=zlib.crc32(payload);assert crc==t['ProfileCrc32'] and hashlib.sha256(payload).hexdigest().upper()==t['ProfileSha256']
 otid=d['identity']['OriginalTrainerId'];seed=crc^otid;assert seed==t['LocalSeed'] and t['PlayerOtid']==otid
 local=seeded(seed);a,local=step(local);b,local=step(local);pid=(((a&0xffffdf00)+0x1000)|(b&255))&0xffffffff
 nature=pid%25;difference=nature;sign=-1
 if difference>12:difference=25-difference;sign=1
 pid=(pid+((21*difference)%25)*256*sign)&0xffffffff;assert pid%25==0
 world=unpack(t['WorldBefore']);enemy_otid,after=step(world);assert t['EnemyOtidDraws']==[enemy_otid] and unpack(t['WorldAfter'])==after
 mon=d['trainerParty']['Slots'][0];assert mon['Species']==species and mon['Level']==level and mon['Personality']==pid and mon['MaxHp']==hp and mon['Hp']==0
 assert [m['MoveId']for m in mon['Moves']]==moves and mon['HeldItem'] is None
 assert d['trainerRequest']['TrainerSymbol']==name and d['trainerRequest']['NoIntroContinue131'] and d['trainerPhase']=='Completed'
 state=d['state'];world=state['World'];assert world['Map']=='MAP_ROUTE103' and world['Variables']['VAR_BIRCH_LAB_STATE']==4 and world['Variables']['VAR_OLDALE_RIVAL_STATE']==1
 assert {'FLAG_DEFEATED_RIVAL_ROUTE103','FLAG_HIDE_ROUTE_103_RIVAL'}<=set(world['Flags'])
 assert len(world['RewardLedger'])==1 and world['RewardLedger'][0].startswith('trainer-scene:FLAG_NATIVE_BIT_'+str(trainerid+1280)+':')
 # Rival class15 * final level5 * source payout factor4.
 assert state['Money']==3000+15*5*4
 assert any(o['Map']=='MAP_ROUTE103' and o['Result']['Opponent']is not None for o in d['encounters'])
 assert state['Party'][0]['Level']>=9 and state['Party'][0]['Hp']>0
 assert d['campaign']['Scene']['FreshCampaign'] and any(x['kind']=='RivalInput'for x in d['observations'])
 return dict(Status='PASS',Symbol=name,Species=species,Level=level,Personality=pid,ProfileCrc32=crc,ProfileSha256=t['ProfileSha256'],LocalSeed=seed,EnemyOtid=enemy_otid,WorldDraws=1,Reward=300,SourceHashesVerified=len(hashes),NativeBinaryAbi='NOT_CERTIFIED',Ai='PARTIAL',IndependentBattleOutcomeOracle=False)
