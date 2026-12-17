using Godot;
using Emerald.MapImport;
using Emerald.Application;

public partial class TraversalHost
{
    private void BuildWorldBorders()
    {
        var used=new HashSet<(string Component,int X,int Y)>();
        foreach(var pair in _nodes)
        {
            var map=_maps[pair.Key];
            if(!IsOutdoor(map))continue;
            if(map.Border.Length!=4)throw new InvalidDataException("Unreviewed Emerald border pattern.");
            var connected=_forgeComponents?.GetValueOrDefault(pair.Key) ?? ConnectedMapLayout.Place(_session.Catalogue,pair.Key);
            string group=string.Join('/',connected.Keys.Order(StringComparer.Ordinal));
            var placement=_placements[pair.Key];
            var root=new Node2D{Name="OriginalMapBorder"};pair.Value.AddChild(root);
            var layers=new Dictionary<int,TileMapLayer>();
            foreach(int bg in new[]{3,2,1})
            {
                var layer=new TileMapLayer{Name="BG"+bg,ZIndex=(3-bg)*10,TileSet=pair.Value.GetNode<TileMapLayer>("BG3").TileSet,CollisionEnabled=false,NavigationEnabled=false,OcclusionEnabled=false};
                root.AddChild(layer);layers[bg]=layer;
            }
            var metas=map.Metatiles.ToDictionary(m=>m.Id);
            var atlas=map.Atlas.ToDictionary(a=>(a.TileId,a.Palette));
            for(int y=-8;y<map.Height+8;y++)for(int x=-8;x<map.Width+8;x++)
            {
                int gx=placement.X/16+x,gy=placement.Y/16+y;
                // Connected maps own their real cells. Border graphics never
                // cover a neighbour, alter collision or introduce a map cell.
                if(connected.Keys.Any(id=>gx>=_placements[id].X/16&&gx<_placements[id].X/16+_session.Catalogue.Find(id)!.Width
                    &&gy>=_placements[id].Y/16&&gy<_placements[id].Y/16+_session.Catalogue.Find(id)!.Height))continue;
                if(!used.Add((group,gx,gy)))continue;
                // fieldmap.c GetBorderBlockAt: MAP_OFFSET7 plus1 cancels in
                // the 2x2 parity. Signed bitwise parity handles negative cells.
                int id=map.Border[(x&1)+2*(y&1)]&0x3ff;
                var meta=metas[id];
                int unused=meta.LayerType switch{0=>3,1=>1,2=>2,_=>throw new InvalidDataException("Border layer unavailable.")};
                for(int q=0;q<4;q++)Put(unused,x*2+q%2,y*2+q/2,MapImporter.DecodeTile(meta.LayerType==0?(ushort)0x3014:(ushort)0));
                for(int q=0;q<8;q++)Put(MapImporter.BackgroundFor(meta.LayerType,q),x*2+q%2,y*2+q%4/2,meta.Tiles[q]);
            }
            void Put(int bg,int x,int y,TileReference tile)
            {
                var entry=atlas[(tile.TileId,tile.Palette)];
                int flip=(tile.FlipH?(int)TileSetAtlasSource.TransformFlipH:0)|(tile.FlipV?(int)TileSetAtlasSource.TransformFlipV:0);
                layers[bg].SetCell(new(x,y),0,new(entry.Index%32,entry.Index/32),flip);
            }
        }
    }
    private static bool IsOutdoor(ImportedMap map)=>map.Header.GetProperty("map_type").GetString() is "MAP_TYPE_TOWN" or "MAP_TYPE_CITY" or "MAP_TYPE_ROUTE";
}
