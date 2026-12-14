using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;
/// <summary>Application owns the encounter, party and one RNG stream. Battle/PartyBattleSession own all combat calculations.</summary>
public sealed class StarterRescueSession(WorldState world,ApplicationGameState state)
{
    private static readonly SpeciesId[] Starters = [SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip];
    private static readonly EventPokemonCandidate[] StarterCandidates =
        Starters.Select(species => new EventPokemonCandidate(species.ToString(), (ushort)species, 5)).ToArray();

    internal EventPokemonSelectionSession Selection { get; init; } = new();
    internal static SpeciesId SpeciesForChoice(int choice) => (uint)choice < Starters.Length
        ? Starters[choice] : throw new NotSupportedException("Invalid source starter choice.");
    private ref Sfc32Random Random => ref state.Random;
    private string? _owner;private string _phase="Idle",_message="";private int _starter=1,_action,_move;private long _revision;
    private PartyBattleSession? _battle;
    private bool? _opponentShiny002;
    private readonly List<CampaignTurn066> _turns=[];
    public PartyState Party => state.Party;
    public string? LastOutcome {get;private set;}
    public IReadOnlyList<CampaignTurn066> Turns=>_turns.ToArray();
    public CampaignBattleSnapshot? Snapshot
    {
        get
        {
            if(_owner is null)return null;var b=_battle?.Battle;
            var moves=b?.PlayerMoves.Select(m=>new CampaignMoveView(m,MoveCatalog.Get(m).Name,b.PlayerPp[m],MoveCatalog.Get(m).Pp){Type=MoveCatalog.Get(m).Type}).ToArray()??[];
            var picker = _phase == "Choosing" ? Selection.View : null;
            return new(_owner,_revision,picker?.Phase ?? _phase,picker?.Selection ?? _starter,picker?.Yes ?? true,_action,_move,_message,b?.Player.Species,b?.Opponent.Species,b?.Player.Level??0,b?.Opponent.Level??0,b?.PlayerHp??0,b?.Player.CalculateStats().Hp??0,b?.OpponentHp??0,b?.Opponent.CalculateStats().Hp??0,moves,LastOutcome,state.RandomState)
            { PlayerIdentity003=Party.Active?.Personality??0,PlayerShiny002=Party.Active is {} displayed?PokemonAppearanceRules002.IsShiny(displayed):null,
                OpponentShiny002=_opponentShiny002,
                PlayerGender=Party.Active is {} mon?BattleCardData001.Gender(mon.Personality,SpeciesCatalog.Get(mon.Pokemon.Species).GenderRatio):null,PlayerExperience=Party.Active is {} active?BattleExperienceView001.From(active.Pokemon):null };
        }
    }
    public bool ExecuteChooseStarter(string execution)
    {
        if(_owner is null)
        {
            if(state.PlayerIdentity is null||state.IsPlayerIdentityInitializationPending||!world.IsFreshNewGame||world.Position!=new Emerald.World.MapPosition("MAP_ROUTE101",6,13)||world.GetVar("VAR_ROUTE101_STATE")!=2||!world.HasFlag("FLAG_RESCUED_BIRCH")||!world.HasFlag("FLAG_SYS_POKEMON_GET")||Party.Count!=0)throw new NotSupportedException("Starter service requires the original fresh Route101 bag script and an empty party.");
            Selection.Start(execution, StarterCandidates, canCancel: false, initialSelection: 1);
            _owner = execution;
            _phase = "Choosing";
            _starter = 1;
            _revision++;
            _message = "Choose a POKéMON!";
            return false;
        }
        if(_owner!=execution)throw new InvalidOperationException("Starter/battle continuation owner mismatch.");
        if(_phase!="Returning")return false;
        world.SaveMusic("MUS_DUMMY");_owner=null;_phase="Idle";return true;
    }
    public bool Submit(string execution,long revision,CampaignBattleCommand command)
    {
        if(_owner!=execution||revision!=_revision||_phase is "Idle" or "Returning")return false;
        if (_phase == "Choosing")
        {
            var picker = Selection.View ?? throw new InvalidOperationException("Starter selection unavailable.");
            if (!Selection.Submit(execution, picker.Revision, command))
                return false;
            if (Selection.TakeResult(execution) is { Index: int selected })
            {
                _starter = selected;
                BeginBattle();
            }
        }
        else if(_phase=="Actions")
        {
            _action=BattleMenuGrid001.Navigate(_action,4,command);
            if(command==CampaignBattleCommand.Confirm)
            {
                if(_action==0)_phase="Moves";
                else{_phase="Notice";_message=_action switch{1=>"The BAG is empty.",2=>"There is no other POKéMON to switch to.",_=>"Don't leave PROF. BIRCH!"};}
            }
        }
        else if(_phase=="Moves")
        {
            int count=_battle!.Battle.PlayerMoves.Count;
            _move=BattleMenuGrid001.Navigate(_move,count,command);
            if(command==CampaignBattleCommand.Cancel)_phase="Actions";
            if(command==CampaignBattleCommand.Confirm)
            {
                var selected=_battle.Battle.PlayerMoves[_move];if(_battle.Battle.PlayerPp[selected]==0)return false;Resolve(selected);
            }
        }
        else if(command==CampaignBattleCommand.Confirm)
        {
            if(_phase=="Notice")_phase="Actions";
            else if(_phase=="TurnMessage")_phase=_battle!.Battle.Status==BattleStatus.AwaitingAction?"Actions":"Result";
            else if(_phase=="Result")_phase="Returning";
        }
        _revision++;return true;
    }
    private void BeginBattle()
    {
        // Validate the whole supported content slice before acquiring a Pokémon or consuming RNG.
        var species=SpeciesForChoice(_starter);_=CampaignBattleRules066.InitialMoves(species,5);_=CampaignBattleRules066.InitialMoves(SpeciesId.Zigzagoon,2);
        var pending=Random;
        var player=CampaignBattleRules066.Create(species,5,ref pending) with {OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId};
        if (state.CampaignServices005 is not null)
        {
            // The preceding source boundary requires Route 101. MAPSEC_ROUTE_101 is 16.
            player = player with
            {
                Pokerus = 0, // freshly created source mon, not an inferred legacy byte
                Origin005 = new(world.PlayerName, checked((byte)world.PlayerGender), 5, 16,
                    3, 1, SpeciesCatalog.Get(species).Friendship, 0, 0, false, false)
            };
        }
        var opponent=CampaignBattleRules066.Create(SpeciesId.Zigzagoon,2,ref pending);
        // The scripted wild creation uses OTID_STRUCT_PLAYER_ID and the fresh
        // zero modifier. This presentation projection never draws another PID.
        bool opponentShiny=PokemonAppearanceRules002.IsShiny(opponent.Personality,state.PlayerIdentity!.OriginalTrainerId,false);
        var candidate=new PartyState();candidate.Add(player);candidate.SelectActive(0);
        _=new PartyBattleSession(candidate,opponent.Pokemon,opponent.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true,criticalOptions:new(FirstBattle:true));
        Random=pending;_opponentShiny002=opponentShiny;
        Party.Add(player);Party.SelectActive(0);world.SetVar("VAR_STARTER_MON",_starter);world.SetVar("VAR_RESULT",_starter);
        state.CampaignServices005?.Acquisition006?.Pokedex?.RegisterCaught(species);
        state.CampaignServices005?.Acquisition006?.Pokedex?.RegisterSeen(opponent.Pokemon.Species);
        _battle=new(Party,opponent.Pokemon,opponent.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true,criticalOptions:new(FirstBattle:true));
        _phase="Actions";_message="Wild ZIGZAGOON appeared!";LastOutcome=null;
    }
    private void Resolve(MoveId move)
    {
        var b=_battle!.Battle;var before=state.RandomState;MoveId? opponentMove=null;TurnResult? result=null;
        if((uint)b.PlayerHp*100/b.Player.CalculateStats().Hp<=CampaignBattleRules066.FleeThreshold)
        {
            _battle.OpponentFlee();LastOutcome="OpponentFled";_message="Wild ZIGZAGOON fled!";
        }
        else
        {
            var legal=b.OpponentPp.Where(m=>m.Value>0).Select(m=>m.Key).ToArray();if(legal.Length==0)throw new NotSupportedException("Source Struggle action requires implementation before this encounter can continue.");
            opponentMove=legal[(int)(((uint)legal.Length*Random.Next16())>>16)];
            result=_battle.ResolveTurn(move,ref Random,opponentMove);
            if(b.Status==BattleStatus.Won)
            {
                b.AwardEffort(CampaignBattleRules066.EnemyEvYield,CampaignBattleRules066.EvCap);b.AwardExperience(CampaignBattleRules066.FirstWildExperience(b.Opponent,b.Player));LastOutcome="Won";
            }
            else if(b.Status==BattleStatus.Lost)LastOutcome="Lost";
            _message=$"{b.Player.Species} used {MoveCatalog.Get(move).Name}!\n"+(result.Value.Opponent.Executed?$"ZIGZAGOON used {MoveCatalog.Get(opponentMove.Value).Name}!":b.Status==BattleStatus.Won?"Wild ZIGZAGOON fainted!":"");
        }
        _battle.Snapshot();_turns.Add(new(_turns.Count+1,move,opponentMove,result,LastOutcome??"AwaitingAction",before,state.RandomState));_phase="TurnMessage";
    }
    public void HealParty()
    {
        if(Party.Count==0)throw new InvalidOperationException("Cannot heal an unacquired campaign party.");
        state.HealPlayerParty005();
    }
    public void Cancel(string execution)
    {
        if (_owner != execution)
            return;
        Selection.Close(execution);
        _owner = null;
        _phase = "Idle";
    }
}
