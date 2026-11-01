from workflow import *
import re,math
MAP='MAP_OLDALE_TOWN';ACTOR='LOCALID_FOOTPRINTS_MAN'
SOURCE=ROOT/'content/original';SCRIPT=SOURCE/'data/maps/OldaleTown/scripts.inc'
def block(label):
 m=re.search(r'^'+re.escape(label)+r':{1,2}[^\r\n]*\r?\n(.*?)(?=^\w+:{1,2}|\Z)',read(SCRIPT),re.M|re.S)
 assert m,label
 rows=[]
 for line in m[1].splitlines():
  line=line.strip()
  if line and not line.startswith(('@','.')):
   p=line.split(maxsplit=1);rows.append((p[0],p[1]if len(p)>1 else''))
 return rows
def source_oracle(actual,folder):
 header=data(SOURCE/'data/maps/OldaleTown/map.json');source_actor=next(o for o in header['object_events']if o.get('local_id')==ACTOR)
 trigger=next(e for e in header['coord_events']if e['script']=='OldaleTown_EventScript_BlockedPath')
 assert (trigger['x'],trigger['y'],trigger['elevation'],trigger['var_value'])==(0,10,3,'0')
 event=block(trigger['script']);assert [x[0]for x in event]==['lockall','applymovement','applymovement','waitmovement','msgbox','closemessage','applymovement','waitmovement','releaseall','end']
 programs={label:block(label)for label in ['OldaleTown_Movement_PlayerStepBack','OldaleTown_Movement_BackUp','OldaleTown_Movement_ReturnToOriginalPosition']}
 assert all(body[-1][0]=='step_end'for body in programs.values())
 code=read(CSHARP.parent/'work/pokeemerald-expansion/src/event_object_movement.c')
 def count(name):return len(re.findall(r'\bStep\d+\s*,',re.search(r'\b'+name+r'\[\]\s*=\s*\{(.*?)\};',code,re.S)[1]))
 durations={'walk':count('sStep1Funcs'),'walk_fast':count('sStep2Funcs'),'walk_faster':count('sStep4Funcs')}
 assert durations==dict(walk=16,walk_fast=8,walk_faster=4)
 direction={'up':(0,-1,1),'down':(0,1,0),'left':(-1,0,2),'right':(1,0,3)}
 def duration(command):
  if command.startswith('delay_'):return int(command[6:])
  if command.startswith('walk_in_place_faster_'):return 4
  if command.startswith('walk_fast_'):return durations['walk_fast']
  if command.startswith('walk_'):return durations['walk']
  if command in ['lock_facing_direction','unlock_facing_direction']:return 1
  raise AssertionError(command)
 completions=[]
 # Las dos entradas y los ACKs son expectativas de la fixture de teclado, independientes del resolver/scheduler.
 def npc_state(tick):
  x,y=source_actor['x'],source_actor['y'];facing={'UP':1,'DOWN':0,'LEFT':2,'RIGHT':3}.get(source_actor['movement_type'].rsplit('_',1)[-1],0);locked=False
  for begin,label in [(17,'OldaleTown_Movement_BackUp'),(68,'OldaleTown_Movement_ReturnToOriginalPosition'),(140,'OldaleTown_Movement_BackUp'),(188,'OldaleTown_Movement_ReturnToOriginalPosition')]:
   start=begin
   for command,_ in programs[label][:-1]:
    end=start+duration(command)-1
    if tick<start:return x,y,facing
    if command=='lock_facing_direction':locked=True
    elif command=='unlock_facing_direction':locked=False
    elif command.startswith('walk_'):
     dx,dy,d=direction[command.rsplit('_',1)[1]]
     if not locked:facing=d
     if tick>=end and not command.startswith('walk_in_place_'):x+=dx;y+=dy
    start=end+1
  return x,y,facing
 for begin,label,actor,start_xy in [(17,'OldaleTown_Movement_PlayerStepBack','PLAYER',(0,10)),(17,'OldaleTown_Movement_BackUp',ACTOR,(8,9)),(68,'OldaleTown_Movement_ReturnToOriginalPosition',ACTOR,(9,8)),(140,'OldaleTown_Movement_PlayerStepBack','PLAYER',(0,10)),(140,'OldaleTown_Movement_BackUp',ACTOR,(8,9)),(188,'OldaleTown_Movement_ReturnToOriginalPosition',ACTOR,(9,8))]:
  cursor=begin;x,y=start_xy
  for command,_ in programs[label][:-1]:
   cursor+=duration(command)
   if command.startswith('walk_')and not command.startswith('walk_in_place_'):
    dx,dy,_=direction[command.rsplit('_',1)[1]];x+=dx;y+=dy
   completions.append((cursor-1,actor,command,x,y))
 observed=[(s['Tick'],s['ObjectId'],s['Command'],s['Position']['X'],s['Position']['Y'])for s in actual['movement_signals']if s['Kind']=='StepCompleted']
 assert sorted(observed)==sorted(completions),(observed,completions)
 for f in actual['frames']:
  t=f['World']['Tick'];a=next(a for a in f['Actors']if a['LocalId']==ACTOR);assert (a['X'],a['Y'],a['Facing'])==npc_state(t),(folder,t,a,npc_state(t))
  x=0 if t<40 else 1 if t<124 else 0 if t<163 else 1 if t<240 else 2
  assert (f['World']['Map'],f['World']['X'],f['World']['Y'])==(MAP,x,10),(folder,t)
  phase='Idle'if t<16 else'SuspendedForMovement'if t<46 else'SuspendedForChoice'if t<68 else'SuspendedForMovement'if t<99 else'Completed'if t<139 else'SuspendedForMovement'if t<169 else'SuspendedForChoice'if t<188 else'SuspendedForMovement'if t<219 else'Completed'
  assert f['Event']['Phase']==phase,(folder,t,f['Event']['Phase'],phase)
  assert f['Event']['LockCount']==(0 if t<16 else 1 if t<139 else 2)
  assert f['Event']['ReleaseCount']==(0 if t<99 else 1 if t<219 else 2)
 report=dict(status='RUNTIME_VERIFIED',map=MAP,source_script=trigger['script'],source_script_sha256=sha(SCRIPT),source_condition=trigger,
  method='Independent Python interpretation of original ASM action sequences; original C step-table lengths; explicit keyboard/ACK oracle. No C# movement decoder or scheduler used.',frames=len(actual['frames']),source_actions=len(completions),actor_and_player_cells_exact=True,phases_and_locks_exact=True,absolute_C_frame_parity='NOT_TESTED; source action durations in logical-clock contract, not C execution')
 if 'visual_frames'in actual:
  visual=0;by_tick={f['World']['Tick']:f for f in actual['frames']}
  def pixel(position):return [position['X']*16+8,position['Y']*16+16-640]
  def lerp(a,b,p):return [a[i]+(b[i]-a[i])*p for i in [0,1]]
  for v in actual['visual_frames']:
   if v['tick']not in by_tick:continue
   f=by_tick[v['tick']];fraction=v['fraction'];world=f['World'];motions={m['ObjectId']:m for m in f['Movement']}
   def point(actor,pos):
    if actor in motions:
     m=motions[actor];return lerp(pixel(m['From']),pixel(m['To']),min(1,(m['ElapsedTicks']+fraction)/m['DurationTicks']))
    if actor=='PLAYER'and world['Phase']in ['Walking','Transition']:
     return lerp(pixel(world['From']),pixel(world['To']),min(1,(world['DurationTicks']-world['RemainingTicks']+fraction)/world['DurationTicks']))
    return pixel(pos)
   avatar=point('PLAYER',world);assert all(abs(a-b)<=.51 for a,b in zip(v['avatar'],avatar)),(folder,v['tick'],'avatar',v['avatar'],avatar)
   assert v['camera']==[120,-464],(folder,v['tick'],v['camera'])
   actor=next(a for a in f['Actors']if a['LocalId']==ACTOR);node=next(a for a in v['actors']if a['id']==MAP+':'+ACTOR);expected=point(ACTOR,actor)
   assert all(abs(a-b)<=.51 for a,b in zip(node['position'],expected)),(folder,v['tick'],node['position'],expected)
   assert node['diagnostic_marker'];visual+=1
  report['presentation']=dict(render_samples=visual,positions='Pixel rounding tolerance0.51; independent interpolation formula from logical snapshots',camera_exact=True,npc_graphics='Explicit diagnostic marker, no original animated NPC pixel-parity claim')
 dump('source-oracle-'+folder+'.json',report);return report

def data(p):return json.loads(read(p))
