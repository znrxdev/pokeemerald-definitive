using Godot;
using Emerald.Application;
using Emerald.Core;

public partial class BattleOverlay
{
    private Vector2 BounceCenter(CampaignBattleSnapshot view,int actor)
    {
        var species=(actor==0?view.Player:view.Opponent)??throw new InvalidDataException("Bounce participant absent.");
        if (SpriteFor(species, actor == 0) is not { } source) return BattlerAnchor(actor);
        var placed=BattleLayout.Place(source.Ink,actor==0);
        return new(placed.DrawX+source.Texture.GetWidth()/2,placed.DrawY+source.Texture.GetHeight()/2);
    }
    private bool BounceParticipantVisible(int actor,bool ordinary)
    {
        if(Visual?.Event is not {} clip||clip.Actor!=actor)return ordinary;
        if(clip.Kind==BattleVisualKind.BounceCharge)return false;
        if(clip.Kind!=BattleVisualKind.BounceStrike)return ordinary;
        var target=BounceCenter(clip.Before,actor^1);
        return SourceBouncePresentation.Strike(Visual.Tick,(int)target.Y).PokemonVisible;
    }
    private bool DrawBounce(BattleVisualEvent clip,int tick)
    {
        bool charge=clip.Kind==BattleVisualKind.BounceCharge;
        if(!charge&&clip.Kind!=BattleVisualKind.BounceStrike)return false;
        var center=BounceCenter(clip.Before,charge?clip.Actor:clip.Actor^1);
        var frame=charge?SourceBouncePresentation.Charge(tick)
            :SourceBouncePresentation.Strike(tick,(int)center.Y);
        if(frame.BallVisible)
        {
            if(!charge)center.Y=frame.Y;
            DrawSetTransform(center,0,new(256f/frame.MatrixX,256f/frame.MatrixY));
            DrawTexture(EffectTexture("bounce-ball"),new(-32,-32));
            DrawSetTransform(Vector2.Zero);
        }
        if(!charge&&tick>=SourceBouncePresentation.ImpactTick
            &&tick<SourceBouncePresentation.ImpactTick+SourceBouncePresentation.ImpactTicks)
            Particle("impact",BounceCenter(clip.Before,clip.Actor^1),32,32);
        return true;
    }
}
