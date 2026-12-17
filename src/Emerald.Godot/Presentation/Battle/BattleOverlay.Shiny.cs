using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private void DrawShinyStars()
    {
        if(Visual?.Shiny is not {} effects)return;
        foreach(var effect in effects)
        {
            // Nominal singles anchors from sBattlerCoords, deliberately fixed:
            // stars do not follow the species ink box, back motion or x2/y2.
            var anchor=effect.Actor==0?new Vector2(72,80):new Vector2(176,40);
            var stars=SourceShinyPresentation.Stars(effect.Frame)
                .OrderBy(star=>star.Y-star.Size/2).ThenByDescending(star=>star.Ordinal);
            foreach(var star in stars)
            {
                int index=star.Ordinal/2;
                string kind=index==0?"big":index<4?"medium":"small";
                var texture = Artwork("res://ShinyOriginal002/", kind);
                var position=anchor+new Vector2(star.X-star.Size/2,star.Y-star.Size/2);
                base.DrawTexture(texture,position);
                _geometry.Add(new{kind="shinyStar",effect.Actor,effect.Frame,star.Ordinal,Size=star.Size,
                    X=(int)position.X,Y=(int)position.Y,Resource=kind});
            }
        }
    }
}
