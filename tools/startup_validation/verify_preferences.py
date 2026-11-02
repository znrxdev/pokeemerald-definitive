"""Literal independent configuration/empty-party checks. No C# module or private engine oracle."""
from pathlib import Path
import json,hashlib,argparse

def verify(full,read,opening,output):
 a=json.loads(Path(full).read_text());b=json.loads(Path(read).read_text());initial=json.loads(Path(opening).read_text())
 assert a['status']==b['status']=='PASS'and a['process']!=b['process']
 assert a['Options']==b['Options']and a['bindings']==b['bindings']
 assert a['bindings']['A']=='K'and a['bindings']['Start']=='P'and a['bindings']['Up']=='I'
 assert len(a['bindings'])==len(set(a['bindings'].values()))==10
 assert a['Options']['TextSpeed']==2 and a['Options']['WindowFrame']==6
 raw=Path(a['config']).read_bytes();cfg=json.loads(raw)
 assert cfg['Schema']==1 and cfg['Bindings']==a['bindings']and cfg['Options']==a['Options']
 assert 'Party'not in cfg and 'WorldRandom'not in cfg
 assert initial['state']['Party']==[None]*6 and initial['state']['Money']==3000
 assert initial['state']['World']['Map']=='MAP_INSIDE_OF_TRUCK'and initial['state']['World']['PlayerName']=='HOENN'
 assert {'title','key-mapping','name-filled','intro-Rayquaza','intro-Riders','intro-Legends'}<=set(a['captures'])
 report=dict(Status='PASS',Writer=a['process'],Reader=b['process'],ConfigSha256=hashlib.sha256(raw).hexdigest(),BindingCount=10,InitialPartyEmpty=True,Scope='Directed normal UI, no autonomy or native intro timing claim')
 with Path(output).open('x',encoding='utf-8')as f:json.dump(report,f,indent=2)
 print(json.dumps(report,indent=2))

if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('full');p.add_argument('read');p.add_argument('opening');p.add_argument('output');a=p.parse_args();verify(a.full,a.read,a.opening,a.output)
