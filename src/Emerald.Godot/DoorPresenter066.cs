using Godot;
using Emerald.MapImport;
using Emerald.World;

/// <summary>Replaces all three covered metatile layers; never overlays the closed door.</summary>
internal sealed class DoorPresenter066
{
    private readonly Dictionary<MapPosition,DoorPose> _drawn=[];
    public void Update(IReadOnlyList<DoorPose> poses,IReadOnlyDictionary<string,Node2D> nodes,IReadOnlyDictionary<string,ImportedMap> maps)
    {
        var current=poses.ToDictionary(p=>new MapPosition(p.Map,(ushort)p.X,(ushort)p.Y));
        foreach(var key in _drawn.Keys.Where(k=>!current.ContainsKey(k)).ToArray()){Restore(key,nodes[key.Map],maps[key.Map]);_drawn.Remove(key);}
        foreach(var pair in current)
        {
            var p=pair.Value;
            if(_drawn.TryGetValue(pair.Key,out var prior)&&prior.FrameOffset==p.FrameOffset)continue;
            var node=nodes[p.Map];var map=maps[p.Map];
            if(p.FrameOffset<0)Restore(pair.Key,node,map);
            else
            {
                var set=node.GetNode<TileMapLayer>("BG3").TileSet;
                int sourceId=6600+p.Definition.MetatileId;
                if(!set.HasSource(sourceId))
                {
                    var atlas=new TileSetAtlasSource{Texture=GD.Load<Texture2D>("res://Doors066/"+p.Definition.Texture)??throw new InvalidDataException("Missing door texture."),TextureRegionSize=new(8,8)};
                    for(int y=0;y<4;y++)for(int x=0;x<6;x++)atlas.CreateTile(new(x,y));
                    set.AddSource(atlas,sourceId);
                }
                for(int y=0;y<4;y++)for(int x=0;x<2;x++)
                {
                    var pos=new Vector2I(p.X*2+x,(p.Y-1)*2+y);
                    node.GetNode<TileMapLayer>("BG3").SetCell(pos,sourceId,new(p.FrameOffset/256*2+x,y));
                    // Source tile0 is entirely index0; its transparent pixels do not depend on palette.
                    node.GetNode<TileMapLayer>("BG2").SetCell(pos,0,Vector2I.Zero);
                    node.GetNode<TileMapLayer>("BG1").SetCell(pos,0,Vector2I.Zero);
                }
            }
            _drawn[pair.Key]=p;
        }
    }
    private static void Restore(MapPosition p,Node2D node,ImportedMap map)
    {
        foreach(var cell in map.DrawCells.Where(c=>c.X>=p.X*2&&c.X<p.X*2+2&&c.Y>=(p.Y-1)*2&&c.Y<p.Y*2+2))
        {
            int flip=(cell.FlipH?(int)TileSetAtlasSource.TransformFlipH:0)|(cell.FlipV?(int)TileSetAtlasSource.TransformFlipV:0);
            node.GetNode<TileMapLayer>("BG"+cell.Background).SetCell(new(cell.X,cell.Y),0,new(cell.AtlasIndex%32,cell.AtlasIndex/32),flip);
        }
    }
}
