using Emerald.World;
using Emerald.Core;
namespace Emerald.Application;
public sealed record NicknameRequest(string ExecutionId,int Slot,string Current);
internal sealed class SourceSceneSpecials(WorldState world,WallClockSession clock,WorldClock clockState,StarterRescueSession battle,ApplicationGameState state):ISourceSpecialService
{
    public NicknameRequest? Nickname {get;private set;}
    private bool _nicknameDone;
    public bool SubmitNickname(string owner,string? name)
    {
        if(Nickname is not {} request||request.ExecutionId!=owner||_nicknameDone)return false;
        if(name is not null){try{NicknameRules.Validate(name);}catch(ArgumentException){return false;}state.Party.UpdateSlot(request.Slot,p=>p with{Nickname=name});}
        _nicknameDone=true;return true;
    }
    private string? _fadeOwner;private string? _fade;private int _fadeTick;private float _fadeStart;
    public float Darkness{get;private set;}
    public void Tick(){if(_fadeOwner is not null){_fadeTick++;Darkness=_fade=="FADE_TO_BLACK"?_fadeStart+(1-_fadeStart)*Math.Min(1,_fadeTick/16f):_fadeStart*(1-Math.Min(1,_fadeTick/16f));}}
    public bool Execute(string execution,string special)
    {
        if(special.StartsWith("HardwareFade:",StringComparison.Ordinal))special="Fade:"+special[13..];
        if(special=="BufferLeadSpeciesName")
        {
            var mon=state.Party.Slots.OfType<PartyPokemon>().FirstOrDefault()??throw new InvalidOperationException("No source party member to buffer.");
            world.SetTextVariable("STR_VAR_1",SpeciesCatalog.Get(mon.Pokemon.Species).Name.ToUpperInvariant());return true;
        }
        if(special=="ChangePokemonNickname")
        {
            if(Nickname is null)
            {
                int slot=world.GetVar("VAR_0x8004");if(slot is <0 or >=PartyState.MaxPartySize||state.Party.Slots[slot] is not {} mon)throw new NotSupportedException("Nickname slot invalid.");
                Nickname=new(execution,slot,mon.Nickname??"");_nicknameDone=false;return false;
            }
            if(Nickname.ExecutionId!=execution)throw new InvalidOperationException("Nickname continuation owner changed.");
            if(!_nicknameDone)return false;Nickname=null;Darkness=0;return true;
        }
        if(special=="ChooseStarter"){bool complete=battle.ExecuteChooseStarter(execution);if(complete)Darkness=0;return complete;}
        if(special=="HealPlayerParty"){battle.HealParty();return true;}
        if(special.StartsWith("Fade:",StringComparison.Ordinal))
        {
            string mode=special[5..];if(mode is not("FADE_TO_BLACK"or"FADE_FROM_BLACK"))throw new NotSupportedException("Unreviewed source fade: "+mode);
            if(_fadeOwner is null){_fadeOwner=execution;_fade=mode;_fadeTick=0;_fadeStart=Darkness;return false;}
            if(_fadeOwner!=execution||_fade!=mode)throw new InvalidOperationException("Fade continuation mismatch.");
            if(_fadeTick<16)return false;_fadeOwner=null;return true;
        }
        if(special is "StartWallClock" or "Special_ViewWallClock")
        {
            bool complete=clock.Execute(execution,special=="Special_ViewWallClock");
            if(complete)
            {
                Darkness=0;
                if(special=="StartWallClock"){world.SetFlag("FLAG_SYS_CLOCK_SET");world.SetVar("VAR_DAYS",0);world.InitializeBerryTimeOrigin(clockState.MinutesOfDay);}
            }
            return complete;
        }
        if(special=="InitSecretBaseDecorationSprites")
        {
            // NewGame ClearSav1 leaves all playerRoomDecorations=DECOR_NONE. The source loop skips them.
            // Broader decoration/save data is not accepted as empty by this adapter.
            if(!world.IsFreshNewGame||!world.CurrentMap.EndsWith("HOUSE_2F",StringComparison.Ordinal))throw new NotSupportedException("Decoration initialization requires verified fresh empty bedroom inventory.");
            return true;
        }
        if(special=="TurnOffTVScreen")
        {
            var map=world.Maps.Find(world.CurrentMap)!;
            foreach(var cell in map.Cells.Where(c=>world.EffectiveCell(map.Id,c.X,c.Y)!.Behavior==SourceSceneRules066.TelevisionBehavior))world.ApplySourceMetatile((ushort)cell.X,(ushort)cell.Y,SourceSceneRules066.TelevisionOffMetatile,true);
            return true;
        }
        if(special is "GetRivalSonDaughterString" or "GetPlayerBigGuyGirlString")
        {
            string key=special=="GetRivalSonDaughterString"?(world.PlayerGender==0?"Daughter":"Son"):(world.PlayerGender==0?"BigGuy":"BigGirl");
            world.SetTextVariable("STR_VAR_1",SourceSceneRules066.Text(key));return true;
        }
        throw new NotSupportedException("Unimplemented source special: "+special);
    }
    public void Cancel(string execution){if(Nickname?.ExecutionId==execution)Nickname=null;clock.Abort(execution);battle.Cancel(execution);if(_fadeOwner==execution)_fadeOwner=null;Darkness=0;}
}
