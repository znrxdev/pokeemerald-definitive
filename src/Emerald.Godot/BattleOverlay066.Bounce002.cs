using Godot;
using Emerald.Application;
using Emerald.Core;

public partial class BattleOverlay066
{
    private Vector2 BounceCenter002(CampaignBattleSnapshot view,int actor)
    {
        var species=(actor==0?view.Player:view.Opponent)??throw new InvalidDataException("Bounce participant absent.");
        if (SpriteFor(species, actor == 0) is not { } source) return Anchor003(actor);
        var placed=BattleLayout001.Place(source.Ink,actor==0);
        return new(placed.DrawX+source.Texture.GetWidth()/2,placed.DrawY+source.Texture.GetHeight()/2);
    }
    private bool BounceParticipantVisible002(int actor,bool ordinary)
    {
        if(Visual003?.Event is not {} clip||clip.Actor!=actor)return ordinary;
        if(clip.Kind==BattleVisualKind003.BounceCharge002)return false;
        if(clip.Kind!=BattleVisualKind003.BounceStrike002)return ordinary;
        var target=BounceCenter002(clip.Before,actor^1);
        return SourceBouncePresentation002.Strike(Visual003.Tick,(int)target.Y).PokemonVisible;
    }
    private bool DrawBounce002(BattleVisualEvent003 clip,int tick)
    {
        bool charge=clip.Kind==BattleVisualKind003.BounceCharge002;
        if(!charge&&clip.Kind!=BattleVisualKind003.BounceStrike002)return false;
        var center=BounceCenter002(clip.Before,charge?clip.Actor:clip.Actor^1);
        var frame=charge?SourceBouncePresentation002.Charge(tick)
            :SourceBouncePresentation002.Strike(tick,(int)center.Y);
        if(frame.BallVisible)
        {
            if(!charge)center.Y=frame.Y;
            DrawSetTransform(center,0,new(256f/frame.MatrixX,256f/frame.MatrixY));
            DrawTexture(Effect003("bounce-ball"),new(-32,-32));
            DrawSetTransform(Vector2.Zero);
        }
        if(!charge&&tick>=SourceBouncePresentation002.ImpactTick
            &&tick<SourceBouncePresentation002.ImpactTick+SourceBouncePresentation002.ImpactTicks)
            Particle003("impact",BounceCenter002(clip.Before,clip.Actor^1),32,32);
        return true;
    }
}
