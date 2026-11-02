"""Read-only independent binary/header checks for the imported Route103 contract."""
from pathlib import Path
import json,struct,hashlib,argparse

def verify(imported,source,output):
 d=json.loads(Path(imported).read_text());s=Path(source)
 assert (d['Name'],d['Width'],d['Height'])==('Route103',80,22)
 original=json.loads((s/'data/maps/Route103/map.json').read_text())
 assert d['Header']==original
 raw=(s/'data/layouts/Route103/map.bin').read_bytes();values=struct.unpack('<1760H',raw)
 assert len(d['Cells'])==1760
 for i,(word,cell)in enumerate(zip(values,d['Cells'])):
  assert cell==dict(X=i%80,Y=i//80,Raw=word,MetatileId=word&1023,Collision=(word>>10)&3,Elevation=(word>>12)&15)
 assert d['Border']==list(struct.unpack('<4H',(s/'data/layouts/Route103/border.bin').read_bytes()))
 for m in d['Metatiles']:
  primary=m['Id']<512;prefix='data/tilesets/'+('primary/general/'if primary else'secondary/petalburg/');local=m['Id']if primary else m['Id']-512
  word=struct.unpack_from('<H',(s/(prefix+'metatile_attributes.bin')).read_bytes(),local*2)[0]
  assert m['RawAttributes']==word and m['Behavior']==word&255 and m['LayerType']==word>>12
  tiles=struct.unpack_from('<8H',(s/(prefix+'metatiles.bin')).read_bytes(),local*16)
  assert len(m['Tiles'])==8
  for tile,t in zip(tiles,m['Tiles']):assert t==dict(Raw=tile,TileId=tile&1023,Palette=tile>>12,FlipH=bool(tile&1024),FlipV=bool(tile&2048))
 for r in d['Sources']:
  p=s/r['Path'];assert p.stat().st_size==r['Bytes']and hashlib.sha256(p.read_bytes()).hexdigest().upper()==r['Sha256']
 assert d['Header']['connections']==[dict(map='MAP_OLDALE_TOWN',offset=0,direction='down'),dict(map='MAP_ROUTE110',offset=-60,direction='right')]
 assert len(d['Animations'])==5 and len(d['DrawCells'])==21120 and not d['SourceGaps']
 report=dict(Status='PASS',SourceFilesVerified=len(d['Sources']),CellsVerified=1760,MetatilesVerified=len(d['Metatiles']),HeaderActorsAndConnections='SOURCE_EXACT',SourceTilesets=['General','Petalburg'],DrawCellCount=21120,AtlasTiles=len(d['Atlas']),AnimationTracksRetained=5,AnimationRuntime='NOT_IMPLEMENTED_IN_CANONICAL_RENDERER; static first frames',Scope='Independent source binary cells, elevation/collision, metatile attributes/tiles, header and SHA256. Draw composition covered by shared importer regression plus directed runtime; no exhaustive independent pixel oracle claimed.')
 with Path(output).open('x',encoding='utf-8')as f:json.dump(report,f,indent=2)
 print(json.dumps(report,indent=2))

if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('imported');p.add_argument('source');p.add_argument('output');a=p.parse_args();verify(a.imported,a.source,a.output)
