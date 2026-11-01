from workflow import *
from PIL import Image
from collections import Counter

# Segundo decodificador: Pillow para índices PNG y lectura directa struct de los binarios.
# No usa el código C# ni considera su JSON como oráculo de la fuente.
SOURCE=ROOT/'content/original'
tracks=json.loads(read(ROOT/'tests/fixtures/general-animation-reference.json'))['tracks']
def palette(path):
    lines=read(path).splitlines();assert lines[:3]==['JASC-PAL','0100','16']
    result=[]
    for line in lines[3:19]:
        components=[int(v)//8 for v in line.split()]
        result.append(tuple((v<<3)|(v>>2) for v in components))
    return result
def tile_pixel(image,tile,x,y):
    cols=image.width//8
    return image.getpixel(((tile%cols)*8+x,(tile//cols)*8+y))
def original(name):
    header=json.loads(read(SOURCE/'data/maps'/name/'map.json'))
    layout=next(x for x in json.loads(read(SOURCE/'data/layouts/layouts.json'))['layouts']if x['id']==header['layout'])
    assert layout['primary_tileset']=='gTileset_General' and layout['secondary_tileset']=='gTileset_Petalburg'
    w,h=layout['width'],layout['height'];packed=struct.unpack('<'+'H'*(w*h),(SOURCE/layout['blockdata_filepath']).read_bytes())
    primary=SOURCE/'data/tilesets/primary/general';secondary=SOURCE/'data/tilesets/secondary/petalburg'
    images=[Image.open(primary/'tiles.png'),Image.open(secondary/'tiles.png')]
    assert all(im.mode=='P'for im in images)
    meta=[struct.unpack('<'+'H'*(p.stat().st_size//2),p.read_bytes())for p in [primary/'metatiles.bin',secondary/'metatiles.bin']]
    attr=[struct.unpack('<'+'H'*(p.stat().st_size//2),p.read_bytes())for p in [primary/'metatile_attributes.bin',secondary/'metatile_attributes.bin']]
    palettes=[palette((primary if i<6 else secondary)/'palettes'/f'{i:02d}.pal')for i in range(13)]
    anim=[(t,Image.open(primary/'anim'/t['image']))for t in tracks]
    size=(w*16,h*16);layers={i:Image.new('RGBA',size,(0,0,0,0))for i in [1,2,3]};unknown=Image.new('1',size,0);missing=[]
    def draw(word,bg,tx,ty,source_cell,slot):
        tid=word%1024;pal=word//4096;fh=bool(word&1024);fv=bool(word&2048)
        source_index=tid>=512;local=tid-512 if source_index else tid
        frame=next(((t,im)for t,im in anim if t['tile']<=tid<t['tile']+t['count']),None)
        if pal>=13 or (not frame and (local>=(159 if source_index else 512))):
            missing.append(dict(tile=tid,palette=pal,cell=source_cell,slot=slot))
            for yy in range(ty,ty+8):
                for xx in range(tx,tx+8):unknown.putpixel((xx,yy),1)
            return
        im=frame[1]if frame else images[source_index];tile=tid-frame[0]['tile']if frame else local
        for yy in range(8):
            for xx in range(8):
                index=tile_pixel(im,tile,7-xx if fh else xx,7-yy if fv else yy)
                if index:layers[bg].putpixel((tx+xx,ty+yy),(*palettes[pal][index],255))
    for cell,raw in enumerate(packed):
        mid=raw&1023;bank=mid>=512;local=mid-512 if bank else mid;layer=attr[bank][local]//4096
        words=list(meta[bank][local*8:local*8+8]);x=(cell%w)*16;y=(cell//w)*16
        # Tabla independiente, transcrita del switch de field_camera.c.
        if layer==0:backgrounds=[(3,[0x3014]*4),(2,words[:4]),(1,words[4:])]
        elif layer==1:backgrounds=[(3,words[:4]),(2,words[4:]),(1,[0]*4)]
        elif layer==2:backgrounds=[(3,words[:4]),(2,[0]*4),(1,words[4:])]
        else:raise ValueError('Unsupported original layer')
        for bg,tiles in backgrounds:
            for q,word in enumerate(tiles):draw(word,bg,x+(q%2)*8,y+(q//2)*8,cell,q)
    reference=Image.new('RGBA',size,(0,0,0,255))
    for bg in [3,2,1]:reference=Image.alpha_composite(reference,layers[bg])
    dest=OUT/'oracle';dest.mkdir(exist_ok=True);reference.save(dest/(name+'-reference.png'));unknown.save(dest/(name+'-unknown-mask.png'))
    # Comprobación estructural contra fuente, sin reutilizar resultados del decodificador C#.
    imported=json.loads(read(ROOT/'src/Emerald.Godot/Imported'/name/'map.json'))
    assert imported['Header']==header and imported['Layout']==layout
    assert [c['Raw']for c in imported['Cells']]==list(packed)
    for m in imported['Metatiles']:
        bank=m['Id']>=512;idx=m['Id']-512 if bank else m['Id'];assert m['RawAttributes']==attr[bank][idx]
        assert [t['Raw']for t in m['Tiles']]==list(meta[bank][idx*8:idx*8+8])
    return reference,unknown,dict(map=name,cells=len(packed),source_header_exact=True,source_raw_cells_exact=True,source_attributes_and_tile_words_exact=True,unknown_tiles=missing,unknown_pixels=sum(unknown.getdata()),known_pixels=w*h*256-sum(unknown.getdata()))

def compare(folder='map-editor-first'):
    reports=[]
    for name in ['LittlerootTown','Route101']:
        reference,unknown,report=original(name)
        actual=Image.open(OUT/folder/(name+'-map.png')).convert('RGBA');assert actual.size==reference.size
        mismatch=[]
        for y in range(reference.height):
            for x in range(reference.width):
                if not unknown.getpixel((x,y))and actual.getpixel((x,y))!=reference.getpixel((x,y)):
                    if len(mismatch)<10:mismatch.append(dict(x=x,y=y,expected=reference.getpixel((x,y)),actual=actual.getpixel((x,y))))
        count=sum(1 for y in range(reference.height)for x in range(reference.width)if not unknown.getpixel((x,y))and actual.getpixel((x,y))!=reference.getpixel((x,y)))
        report.update(runtime=folder,pixel_mismatches=count,samples=mismatch,status='PASS_KNOWN_PIXELS'if count==0 else'FAIL',full_visual_equivalence='PARTIAL_SOURCE_GAPS'if report['unknown_pixels']else('PASS'if count==0 else'FAIL'))
        reports.append(report)
    dump('oracle-'+folder+'.json',dict(method='Pillow source indices + direct binary structs + independently transcribed GBA BG composition; compared with actual Godot SubViewport pixels. Gap regions explicitly excluded, never counted as valid pixels.',maps=reports))
    print(json.dumps(reports,ensure_ascii=False),flush=True)
    assert all(r['pixel_mismatches']==0 for r in reports)

if __name__=='__main__':compare(__import__('sys').argv[1]if len(__import__('sys').argv)>1 else'map-editor-first')
