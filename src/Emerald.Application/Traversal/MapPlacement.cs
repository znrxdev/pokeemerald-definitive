using Emerald.World;
namespace Emerald.Application;
public sealed record MapPlacement(string Map,int X,int Y);
public static class ConnectedMapLayout
{
    public static IReadOnlyDictionary<string,MapPlacement> Place(IWorldMapData catalogue,string root)
    {
        var positions=new Dictionary<string,MapPlacement>{{root,new(root,0,0)}};var queue=new Queue<string>();queue.Enqueue(root);
        while(queue.TryDequeue(out var id))
        {
            var map=catalogue.Find(id)!;var p=positions[id];
            foreach(var c in map.Connections)
            {
                if(c.SeparateView || catalogue.Find(c.DestinationMap) is not {} dest)continue;
                var next=c.Direction switch
                {
                    Facing.Up=>new MapPlacement(dest.Id,p.X+c.Offset*16,p.Y-dest.Height*16),
                    Facing.Down=>new MapPlacement(dest.Id,p.X+c.Offset*16,p.Y+map.Height*16),
                    Facing.Left=>new MapPlacement(dest.Id,p.X-dest.Width*16,p.Y+c.Offset*16),
                    _=>new MapPlacement(dest.Id,p.X+map.Width*16,p.Y+c.Offset*16)
                };
                if(positions.TryGetValue(dest.Id,out var existing)){if(existing!=next)throw new InvalidDataException("Inconsistent map connection placement.");}
                else{positions.Add(dest.Id,next);queue.Enqueue(dest.Id);}
            }
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string,MapPlacement>(positions);
    }
}
