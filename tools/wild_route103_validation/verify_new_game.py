"""Independent normal UI campaign checks. No calls into the C# generator or Battle resolver."""
from pathlib import Path
import json,re,hashlib,argparse
MASK=(1<<32)-1

def step(s):
    a,b,c,n,stream=s
    value=(a+b+n)&MASK
    return value,(b^(b>>9),(9*c)&MASK,(value+((c<<21)|(c>>11)))&MASK,(n+stream)&MASK,stream)

def seeded(seed):
    s=(0,0,seed,1,1)
    for _ in range(16):_,s=step(s)
    return s

def unpack(d):return tuple(d[k] for k in ("A","B","C","Counter","Stream"))

def check(opening_path,story_path,loaded_path,output,source_root):
    opening=json.loads(Path(opening_path).read_text());story=json.loads(Path(story_path).read_text());loaded=json.loads(Path(loaded_path).read_text())
    assert {opening['process'],story['process'],loaded['process']}.__len__()==3
    for d in [opening,story,loaded]:
        assert d['status']=='PASS' and d['kind']=='NORMAL_UI_PROGRAMMED_INPUTS_NOT_AUTONOMOUS_GAMEPLAY'
        assert d['identity']==opening['identity']
        assert d['campaign']['RngContract']=='edition-new-game-stream1-v1'
        receipt=json.loads(Path(str(Path(d['save']).parents[2])).joinpath('context.json').read_text()) if False else None
    first=opening['observations'][0];trace=first['trace'];s=seeded(trace['EntropySeed']);a,s=step(s);b,s=step(s)
    assert ((b>>16)<<16)|(a>>16)==trace['OriginalTrainerId']==opening['identity']['OriginalTrainerId']
    assert s==unpack(trace['AfterIdentity'])==unpack(opening['rng'])
    start=opening['state'];world=start['World'];assert world['Map']=='MAP_INSIDE_OF_TRUCK' and (world['X'],world['Y'])==(2,2) and world['Facing']==0
    assert start['Party']==[None]*6 and start['ActiveSlot']==-1 and start['Money']==3000 and start['Inventory']['Items']==[]
    assert opening['campaign']['PcItems']==[{'Id':28,'Count':1}]
    # Compare the actual original reset flags, not the emitted C# event program.
    text=(Path(source_root)/'data/scripts/new_game.inc').read_text()
    block=text.split('EventScript_ResetAllMapFlags::',1)[1].split('EventScript_ResetAllMapFlagsFrlg::',1)[0]
    flags=re.findall(r'^\s*setflag (FLAG_\w+)',block,re.M)
    assert set(world['Flags'])==set(flags) and len(world['Flags'])==len(set(flags))==159
    berries=re.findall(r'^\s*setberrytree\s+(BERRY_TREE_\w+),\s*(BERRY_ID_\w+),\s*BERRY_STAGE_BERRIES',text,re.M)
    actual=opening['campaign']['Scene']['BerryTrees'];assert {(b['TreeId'],b['BerryId']) for b in actual}==set(berries) and len(actual)==80
    assert story['observations'][0]['origin']==4 and unpack(story['observations'][0]['random'])==s
    # Choosing the starter consumes exactly PID32 and IV32; enemy construction then consumes PID32/IV32.
    pid,s=step(s);iv,s=step(s);enemy_pid,s=step(s);enemy_iv,s=step(s)
    party=story['state']['Party'];assert len([p for p in party if p is not None])==1
    mon=party[0];assert mon['Species'] in (252,255,258) and mon['Personality']==pid and mon['Nature']==pid%25
    import base64
    ivs=bytes((iv>>shift)&31 for shift in [0,5,10,16,21,26]);assert base64.b64decode(mon['IVs'])==ivs
    assert mon['AbilityId']=={252:65,255:66,258:67}[mon['Species']]
    assert story['campaign']['PartyOriginalTrainerIds']==[opening['identity']['OriginalTrainerId'],None,None,None,None,None]
    assert story['state']['Money']==3000
    final=story['state']['World'];assert final['Map']=='MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB' and final['Variables']['VAR_BIRCH_LAB_STATE']==3 and final['Variables']['VAR_ROUTE101_STATE']==3
    assert final['Variables']['VAR_STARTER_MON']=={252:0,255:1,258:2}[mon['Species']]
    for flag in ['FLAG_SET_WALL_CLOCK','FLAG_RESCUED_BIRCH','FLAG_SYS_POKEMON_GET']:assert flag in final['Flags']
    assert 'FLAG_HIDE_ROUTE_101_BOY' not in final['Flags']
    assert story['campaign']['Clock']['Configured']
    turns=story['turns'];assert turns and turns[-1]['Outcome'] in ('Won','OpponentFled')
    assert unpack(turns[0]['Before'])==s
    # Independent SFC transitions check no resets/splices. This does not certify the full native AI RNG prefix.
    for t in turns:
        assert unpack(t['Before'])==s
        count=t['After']['Counter']-s[3];assert 0<=count<30
        for _ in range(count):_,s=step(s)
        assert s==unpack(t['After'])
    assert s==unpack(story['rng'])==unpack(loaded['rng'])
    assert story['state']==loaded['state'] and story['campaign']==loaded['campaign']
    assert story['saveSha256']==loaded['saveSha256'] and story['fingerprint']==loaded['fingerprint']==loaded['loadedFingerprint']
    assert loaded['origin']==4 and any(o['kind']=='F9ReloadStable' for o in loaded['observations'])
    next_value,_=step(s)
    result=dict(Status='PASS',Scope='Normal UI directed source opening; not autonomous gameplay/native complete init',Processes=[opening['process'],story['process'],loaded['process']],SourceResetFlags=159,InitialBerryTrees=80,Identity=opening['identity']['OriginalTrainerId'],InitialPartyEmpty=True,StarterSpecies=mon['Species'],StarterPid=pid,OriginalTrainerIdPersisted=True,SourceLabConversationCompleted=True,Turns=len(turns),Outcome=turns[-1]['Outcome'],SaveSha256=story['saveSha256'],NextRandom=next_value,NoNativeFullInitializationRngClaim=True,AutonomousGameplay='NOT_TESTED')
    with Path(output).open('x') as f:json.dump(result,f,indent=2)
    print(json.dumps(result,indent=2));return result

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('opening');p.add_argument('story');p.add_argument('loaded');p.add_argument('output');p.add_argument('source');a=p.parse_args();check(a.opening,a.story,a.loaded,a.output,a.source)
