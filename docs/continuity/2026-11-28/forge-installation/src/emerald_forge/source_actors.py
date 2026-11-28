"""Finite literal object-event graphics resolver; unsupported forms fail closed.
No preprocessor evaluation or active C beta-profile inference.
"""
from pathlib import Path
import re,hashlib
from .core import ForgeError,MissingResourceError,IncompletePlanError,canonical_json,read_json,safe_relative,Registry,Resource,bundle,trusted_workspace
from .source_assets import asset_plan
BASE='src/data/object_events/'
FILES=[BASE+'object_event_graphics_info_pointers.h',BASE+'object_event_graphics_info.h',BASE+'object_event_pic_tables.h',BASE+'object_event_graphics.h',BASE+'object_event_anims.h','src/event_object_movement.c','include/sprite.h','spritesheet_rules.mk']

def single(pattern,text,description,flags=0):
 rows=re.findall(pattern,text,flags)
 if len(rows)!=1:raise ForgeError(f'actor binding missing/ambiguous {description}: {len(rows)}')
 return rows[0]

def explicit_frames(body,width,height):
 pattern=r'overworld_frame\((\w+),\s*(\d+),\s*(\d+),\s*(\d+)\),'
 rows=re.findall(pattern,body)
 if not rows or re.sub(pattern,'',body).strip():raise ForgeError('unsupported explicit frame table')
 if len(rows)>1024 or len({r[0] for r in rows})!=1:raise ForgeError('ambiguous/oversized explicit frame table')
 if any((int(w)*8,int(h)*8)!=(width,height) or int(i)>1023 for _,w,h,i in rows):raise ForgeError('explicit frame geometry/index mismatch')
 return rows[0][0],[int(r[3]) for r in rows]

def original_art_branch(text):
 pattern=r'(?m)^#if defined\(BETA01_DEMO\) && !defined\(NATIVE_ORIGINAL_ART\)\s*\n([^#]*?)^#else\s*\n([^#]*?)^#endif\b[^\r\n]*'
 def select(match):
  declarations=lambda value:re.findall(r'\b(\w+)\[\]\s*=\s*INCGFX_\w+\(',value)
  if not declarations(match[1]) or declarations(match[1])!=declarations(match[2]):raise ForgeError('unreviewed original-art conditional declarations')
  return match[2]
 return re.sub(pattern,select,text,flags=re.M)

def finite_animation_frames(body):
 pattern=r'ANIMCMD_FRAME\(\s*(\d+),\s*(\d+)\s*(,\s*\.hFlip\s*=\s*TRUE)?\s*\)\s*,?'
 rows=re.findall(pattern,body)
 remaining=re.sub(pattern,'',body).strip()
 if not rows or not re.fullmatch(r'ANIMCMD_END\s*,?',remaining):raise ForgeError('unsupported nonfinite/ambiguous extra actor animation')
 if any(int(frame)>1023 or not 1<=int(ticks)<=65535 for frame,ticks,_ in rows):raise ForgeError('extra actor frame/duration out of bounds')
 return [{'Frame':int(frame),'Ticks':int(ticks),'FlipH':bool(flip)} for frame,ticks,flip in rows]

def actor_plan(source:Path,ids:list[str],extra_files:list[str]|None=None,source_profile='literal',extra_animations:list[str]|None=None):
 if source_profile not in ['literal','original-art']:raise ForgeError('unknown actor source profile')
 requested=sorted(set(extra_animations or []))
 if any(not re.fullmatch(r'ANIM_[A-Z0-9_]+',name) for name in requested):raise ForgeError('invalid additional actor animation name')
 text={p:safe_relative(source,p).read_text(encoding='utf-8') for p in FILES}
 if source_profile=='original-art':text[FILES[3]]=original_art_branch(text[FILES[3]])
 extras=set(FILES)|set(extra_files or []);symbols=set();actors=[]
 for identity in sorted(set(ids)):
  if not re.fullmatch(r'OBJ_EVENT_GFX_[A-Z0-9_]+',identity):raise ForgeError('invalid literal graphics ID: '+identity)
  info=single(r'\['+re.escape(identity)+r'\]\s*=\s*&([A-Za-z0-9_]+)',text[FILES[0]],identity)
  body=single(r'\b'+info+r'\s*=\s*\{(.*?)\};',text[FILES[1]],info,re.S)
  def field(name):return single(r'\.'+name+r'\s*=\s*&?([A-Za-z0-9_]+)',body,info+'.'+name)
  width,height=int(field('width')),int(field('height'));palette_tag=field('paletteTag');table=field('images');anims=field('anims')
  static_large=(width,height)==(48,48) and anims=='sAnimTable_Inanimate' and int(field('size'))==1152
  if field('compressed')!='FALSE' or not (static_large or width in [16,32] and height in [16,32]):raise ForgeError('unsupported compressed/geometry actor '+identity)
  picbody=single(r'\b'+table+r'\[\]\s*=\s*\{(.*?)\};',text[FILES[2]],table,re.S)
  matched=re.fullmatch(r'\s*overworld_ascending_frames\((\w+),\s*(\d+),\s*(\d+)\),\s*',picbody)
  fixed=re.fullmatch(r'\s*obj_frame_tiles\((\w+)\),\s*',picbody)
  frame_indices=None
  if matched:
   pic=matched.group(1)
   if (int(matched.group(2))*8,int(matched.group(3))*8)!=(width,height):raise ForgeError('frame geometry mismatch '+identity)
  elif fixed:pic=fixed.group(1)
  else:pic,frame_indices=explicit_frames(picbody,width,height)
  macro,args=single(r'\b'+pic+r'\[\]\s*=\s*(INCGFX_\w+|INCBIN_\w+)\((.*?)\);',text[FILES[3]],pic,re.S)
  paths=[p for p in re.findall(r'"([^"\n]+)"',args) if '/' in p];images=[]
  for path in paths:
   if path.endswith('.4bpp'):
    # Only conversion rules explicitly listed in original spritesheet_rules.mk are accepted.
    rule=path.removeprefix('graphics/object_events/pics')
    if '$(OBJEVENTGFXDIR)'+rule+': %.4bpp: %.png' not in text['spritesheet_rules.mk']:raise ForgeError('unverified generated image '+path)
    path=path[:-5]+'.png'
   if not path.endswith('.png') or not safe_relative(source,path).is_file():raise MissingResourceError('original actor image unavailable: '+path)
   images.append(path);extras.add(path)
  pal=single(r'\{\s*(gObjectEventPal_\w+)\s*,\s*'+palette_tag+r'\s*\}',text['src/event_object_movement.c'],palette_tag)
  symbols.add(pal)
  animations={}
  if anims!='sAnimTable_Inanimate':
   animbody=single(r'\b'+anims+r'\[\]\s*=\s*\{(.*?)\};',text[FILES[4]],anims,re.S)
   for key,name in re.findall(r'\[(ANIM_STD_(?:FACE|GO)_(?:SOUTH|NORTH|WEST|EAST))\]\s*=\s*(\w+)',animbody):
    seq=single(r'\b'+name+r'\[\]\s*=\s*\{(.*?)\};',text[FILES[4]],name,re.S)
    frames=[{'Frame':int(f),'Ticks':int(t),'FlipH':'.hFlip = TRUE' in tail} for f,t,tail in re.findall(r'ANIMCMD_FRAME\((\d+),\s*(\d+)([^)]*)\)',seq)]
    if not frames:raise ForgeError('empty original animation '+name)
    animations[key]=frames
   for key in requested:
    name=single(r'\['+re.escape(key)+r'\]\s*=\s*(\w+)',animbody,key)
    seq=single(r'\b'+name+r'\[\]\s*=\s*\{(.*?)\};',text[FILES[4]],name,re.S)
    animations[key]=finite_animation_frames(seq)
  elif requested:raise ForgeError('inanimate actor cannot supply requested animation')
  actors.append({'GraphicsId':identity,'InfoSymbol':info,'PicTable':table,'PaletteTag':palette_tag,'PaletteSymbol':pal,'Width':width,'Height':height,'Images':images,'Animations':animations,'Inanimate':anims=='sAnimTable_Inanimate'})
  if frame_indices is not None:actors[-1]['FrameIndices']=frame_indices
 assets=asset_plan(source,[FILES[3]],sorted(symbols),sorted(extras))
 for actor in actors:actor['Palette']=next(x['files'][0] for x in assets['declarations'] if x['symbol']==actor['PaletteSymbol'])
 result={'schema':1,'kind':'source-actors-065','ids':sorted(set(ids)),'extra_files':sorted(set(extra_files or [])),'assets':assets,'Actors':actors,'limits':'Literal original standard/inanimate profiles only. No preprocessor or custom beta art equivalence.'}
 if source_profile!='literal':
  result['source_profile']=source_profile
  result['limits']='Explicit original-art branch of exact BETA01_DEMO/NATIVE_ORIGINAL_ART guard only; not an inferred active C build profile. Other ambiguous syntax still rejected.'
 if requested:result['extra_animations']=requested
 result['plan_sha256']=hashlib.sha256(canonical_json(result).encode()).hexdigest();return result

def validate_actor_plan(path,source):
 supplied=read_json(path)
 if supplied.get('kind')!='source-actors-065':raise ForgeError('invalid actor plan')
 current=actor_plan(source,supplied['ids'],supplied.get('extra_files',[]),supplied.get('source_profile','literal'),supplied.get('extra_animations'))
 if canonical_json(current)!=canonical_json(supplied):raise IncompletePlanError('actor source binding/hash differs')
 return {'valid':True,'plan':current}

def bundle_actors(path,source,output):
 p=validate_actor_plan(path,source)['plan'];registry=Registry()
 for row in p['assets']['files']:registry.add(Resource(row['path'],'source-actor',str(safe_relative(source,row['path']))))
 return bundle(registry,source,output,[row['path'] for row in p['assets']['files']],trusted_workspace(),asset_plan_sha256=p['plan_sha256'],expected_files=p['assets']['files'])
