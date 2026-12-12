using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record SurfFieldEffectSnapshot002(string Owner,string Phase,int Elapsed,int PartySlot,
    SpeciesId Species,uint Personality,int BannerX,int BannerTop,int BannerBottom,int MonX,bool MonVisible,int StreakOffset)
{
    public bool? Shiny002 {get;init;}
    public BattleDisplayGender001 Gender002 {get;init;}
}

public sealed partial class TraversalSession
{
    private sealed class SurfAction002(string owner,int slot,PartyPokemon member)
    {
        internal readonly string Owner=owner;
        internal readonly int Slot=slot;
        internal readonly PartyPokemon Member=member;
        internal string Phase="FieldPose";
        internal int Elapsed,StreakX;
    }
    private SurfAction002? _surfAction002;
    public bool IsSurfing002=>_world.IsSurfing002;
    public bool SurfOwnsInput002=>_surfAction002 is not null;
    public SurfFieldEffectSnapshot002? SurfEffect002
    {
        get
        {
            if(_surfAction002 is not {} fx)return null;
            int x=0,top=40,bottom=120,monX=120;
            if(fx.Phase is "FieldPose" or "BannerInit" or "Jump") {x=240;top=80;bottom=81;}
            if(fx.Phase=="BannerOpen")
            {x=Math.Max(0,240-fx.Elapsed*16);top=Math.Max(40,80-fx.Elapsed*2);bottom=Math.Min(120,81+fx.Elapsed*2);}
            if(fx.Phase=="BannerClose") {top=Math.Min(80,40+fx.Elapsed*6);bottom=Math.Max(81,120-fx.Elapsed*6);}
            if(fx.Phase=="MonEnter")monX=320-fx.Elapsed*20;
            if(fx.Phase=="MonExit")monX=120-Math.Min(10,fx.Elapsed)*20;
            bool show=fx.Phase is "MonEnter" or "MonHold" or "MonExit";
            return new(fx.Owner,fx.Phase,fx.Elapsed,fx.Slot,fx.Member.Pokemon.Species,fx.Member.Personality,
                x,top,bottom,monX,show,fx.StreakX)
            {
                Shiny002=PokemonAppearanceRules002.IsShiny(fx.Member),
                Gender002=BattleCardData001.Gender(fx.Member.Personality,SpeciesCatalog.Get(fx.Member.Pokemon.Species).GenderRatio)
            };
        }
    }

    private void StartSurf002(string owner,int slot)
    {
        if(_surfAction002 is not null || _remaining!=0 || _warpTicks!=0 || WildOwnsInput || RecoveryOwnsInput ||
            Events?.Menus001?.IsOpen==true || slot<0 || slot>=PartyState.MaxPartySize || Party.Slots[slot] is not {} member ||
            !member.Moves.Any(m=>m.MoveId==SourceSurfRules002.Move))
            throw new InvalidOperationException("The Surf field effect cannot take the current controls.");
        var permission=SourceSurfEligibility002.Inspect(_world,Party);
        if(!permission.Allowed)throw new NotSupportedException(permission.Reason);
        _world.SaveMusic("MUS_DUMMY");
        _surfAction002=new(owner,slot,member);
        Events?.Sounds?.Music(owner,"MUS_SURF","BGM_START");
        _signals.Add(new(_tick,_step,"SurfFieldEffectStarted",_world.CurrentMap,_world.Position.X,_world.Position.Y,owner));
    }

    private bool AdvanceSurf002()
    {
        if(_surfAction002 is not {} fx)return false;
        if(fx.Phase=="Jump")return false; // The ordinary traversal clock owns the jump.
        fx.Elapsed++;
        // BG0 scrolls only while the outdoor task opens the window, waits
        // for the sprite, or closes the window. Init and restore keep HOFS.
        if(fx.Phase is "BannerOpen" or "MonEnter" or "MonHold" or "MonExit" or "BannerClose")
            fx.StreakX-=16;
        int duration=fx.Phase switch
        {
            "FieldPose"=>24,"BannerInit"=>2,"BannerOpen"=>20,"MonEnter"=>10,
            "MonHold"=>30,"MonExit"=>12,"BannerClose"=>7,"BannerRestore"=>2,
            _=>throw new InvalidOperationException("Unknown Surf effect phase.")
        };
        if(fx.Elapsed<duration)return true;
        fx.Elapsed=0;
        fx.Phase=fx.Phase switch
        {
            "FieldPose"=>"BannerInit","BannerInit"=>"BannerOpen","BannerOpen"=>"MonEnter",
            "MonEnter"=>"MonHold","MonHold"=>"MonExit","MonExit"=>"BannerClose",
            "BannerClose"=>"BannerRestore","BannerRestore"=>"Jump",_=>throw new InvalidOperationException()
        };
        if(fx.Phase=="Jump")
        {
            _from=_fromBeforeStep=_world.Position;
            var result=_world.Move(_world.Facing,WorldTravelMode002.EnteringSurf);
            if(result is not (WorldMovementResult.Moved or WorldMovementResult.Warped))
            {
                _surfAction002=null;
                Events?.Sounds?.Music(fx.Owner,_world.DefaultMusic,"BGM_FADE_TO_DEFAULT");
                _signals.Add(new(_tick,_step,"SurfFieldEffectRejected",_from.Map,_from.X,_from.Y,
                    _world.LastMovementBlockReason.ToString()));
                return true;
            }
            _to = _world.Position;
            _step++;
            _movementPhase = MovementPhase.SurfMount;
            _outcome = result.ToString();
            _duration = SourceSurfRules002.JumpTicks;
            _remaining = _duration;
            _signals.Add(new(_tick,_step,"StepStarted",_to.Map,_to.X,_to.Y,"SurfMount"));
            if(result==WorldMovementResult.Warped)EnterMap();
        }
        return true;
    }
}
