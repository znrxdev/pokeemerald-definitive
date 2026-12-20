using Emerald.World;
using Emerald.Core;
namespace Emerald.Application;
public sealed record NicknameRequest(string ExecutionId,int Slot,string Current)
{
    public PokemonNicknameEditor Editor { get; init; } = new();
}
internal sealed partial class SourceSceneSpecials(WorldState world,WallClockSession clock,WorldClock clockState,StarterRescueSession battle,ApplicationGameState state, SourceSoundService sounds, SourceFanfareService fanfare,GameOptions options,NativeMovementScheduler? movement=null,EventDialogueService? dialogue=null,EventPokemonNicknameSession? pokemonNickname=null):ISourceSpecialService
{
    private readonly EventPokemonNicknameSession _pokemonNaming = pokemonNickname ?? new(state.Party);
    private NicknameRequest? _waldaNickname;
    public NicknameRequest? Nickname => _waldaNickname ?? _pokemonNaming.Request;
    public CampaignMenuSession Menus {get;}=new(state,()=>world.HasFlag("FLAG_ADVENTURE_STARTED"),(PlayerAvatar)world.PlayerGender,world.HasFlag,()=>world.PlayerName,()=>(PlayerAvatar)world.PlayerGender,()=>world.CurrentMap,world.GetVar)
    {
        SourceFanfare=fanfare,SourceSounds=sounds,SourceOptions=options,FieldItems=new(world,state,sounds),
        SetPokenavFlag = world.SetFlag,
        PokenavRegion = () => RegionSection(world),
        PokedexNaturalLight = () =>
        {
            using var header = System.Text.Json.JsonDocument.Parse(world.Maps.Find(world.CurrentMap)!.OriginalHeaderJson);
            return header.RootElement.TryGetProperty("map_type", out var type) && type.GetString() is
                "MAP_TYPE_TOWN" or "MAP_TYPE_CITY" or "MAP_TYPE_ROUTE" or "MAP_TYPE_OCEAN_ROUTE";
        },
        PokedexPlayerMarker = () =>
        {
            var map = world.Maps.Find(world.CurrentMap)!;
            using var header = System.Text.Json.JsonDocument.Parse(map.OriginalHeaderJson);
            if (!header.RootElement.TryGetProperty("region_map_section", out var region) ||
                region.GetString() is not { } section || !PokedexHabitat.HasSection(section))
                return null;
            return PokedexHabitat.PlayerMarker(section,
                world.Position.X, world.Position.Y, map.Width, map.Height,
                header.RootElement.TryGetProperty("map_type", out var type) && type.GetString() == "MAP_TYPE_INDOOR");
        }
    };
    private readonly SourcePcScreen _pcScreen=new(world);
    private bool _waldaNamingDone;
    private (string Owner,string Special,int Result)? _completedMenu;
    public int? TakeCompletedResult(string execution,string special)
    {
        if(_completedMenu is not {} result||result.Owner!=execution||result.Special!=special)return null;
        _completedMenu=null;return result.Result;
    }
    public bool SubmitNickname(string owner,string? name)
    {
        if (_waldaNickname is not { } request)
            return _pokemonNaming.Submit(owner, name);
        if (request.ExecutionId != owner || _waldaNamingDone)
            return false;

        var services = WaldaOwner();
        string previous = services.Walda.Phrase;
        if (name is { Length: > WaldaWallpaper.PhraseLength } || name?.Any(char.IsControl) == true)
            return false;
        int result = 1;
        if (string.IsNullOrEmpty(name) && previous.Length == 0)
        {
            services.Walda = services.Walda with { Phrase = "PEEKABOO!" };
            result = 2;
        }
        else if (!string.IsNullOrEmpty(name) && name != previous)
        {
            services.Walda = services.Walda with { Phrase = name };
            result = 0;
        }
        world.SetTextVariable("STR_VAR_1", services.Walda.Phrase);
        _completedMenu = (owner, "DoWaldaNamingScreen", result);
        _waldaNamingDone = true;
        return true;
    }
    private string? _fadeOwner;private string? _fade;private int _fadeTick;private float _fadeStart;
    public float Darkness{get;private set;}
    public void HoldWhiteoutBlack() => Darkness = 1;
    private PokemonCenterHealEffect? _healing;
    private int _healingCues;
    public PokemonCenterHealSnapshot? HealingSnapshot => _healing?.Snapshot;

    public void Tick(long tick)
    {
        TickEasyChat();
        WallyTutorial.Tick(tick);
        RegionMap?.Tick();
        _pcScreen.Tick();
        if (_fadeOwner is not null)
        {
            _fadeTick++;
            float fraction = Math.Min(1, _fadeTick / 16f);
            Darkness = _fade == "FADE_TO_BLACK" ? _fadeStart + (1 - _fadeStart) * fraction : _fadeStart * (1 - fraction);
        }
        if (_healing is not { Active: true } effect) return;
        effect.Advance(tick, fanfare.Snapshot?.TaskActive != true);
        var cues = effect.Cues;
        for (; _healingCues < cues.Count; _healingCues++)
        {
            var cue = cues[_healingCues];
            if (cue.Fanfare) fanfare.Play(cue.ExecutionId, cue.Identity);
            else sounds.Play(cue.ExecutionId, cue.Identity);
        }
    }

    public void ValidateOpeningNurse()
    {
        if (!SourceWhiteoutRules.IsStandardCenter(world.Maps.Find(world.CurrentMap)!) || !world.IsFreshNewGame ||
            world.HasFlag("FLAG_SYS_POKEDEX_GET") && !(world.GetVar("VAR_BIRCH_LAB_STATE") == 5 &&
                world.HasFlag("FLAG_ADVENTURE_STARTED") && state.CampaignServices?.Acquisition?.GcnLinkFlags == 0x803F) ||
            world.GetVar("GAME_STAT_GAME_STAT_ENTERED_HOF") != 0 ||
            state.Party.Count == 0)
            throw new NotSupportedException("The standard Center nurse requires a represented early-campaign party.");
    }

    public int Query(string execution, string special)
    {
        if (special is "SourceItemBallId002" or "SourceItemBallAmount002" or "SourceItemBallSpace002" or "SourceItemBallPocket002")
            return QueryItemBall(execution,special);
        if(special.StartsWith("CheckSourceItem002:",StringComparison.Ordinal) ||
            special.StartsWith("RemoveSourceItem002:",StringComparison.Ordinal))return SourceBagQuery(special);
        return special switch
        {
            "GetMartEmployeeObjectEventId" => QuestionnaireClerk(),
            "CheckSurfParty002"=>CheckSurfParty(),
            "PlayerHasBerries" or "PlayerHasMulch" or "CanWaterBerryPlot"=>QueryBerryPlot(execution,special),
            "GetLastUsedSprayType"=>world.GetVar("VAR_REPEL_STEP_COUNT")<0x8000?114:
                throw new NotSupportedException("Lures require their verified field encounter contract."),
            "GetNumberSprayStrength"=>AvailableSprays().Length,
            "GetSprayId"=>(ushort)AvailableSprays().FirstOrDefault(),
            "CountPlayerTrainerStars" => OpeningTrainerStars(),
            "PlayerNotAtTrainerHillEntrance" => world.CurrentMap == "MAP_TRAINER_HILL_ENTRANCE" ? 0 : 1,
            // Effective PORTABLE link.c disables the wireless discovery backend.
            "BufferUnionRoomPlayerName" => 0,
            "IsStarterInParty" => state.Party.Slots.Any(mon => mon?.Pokemon.Species ==
                StarterRescueSession.SpeciesForChoice(world.GetVar("VAR_STARTER_MON"))) ? 1 : 0,
            "IsPokerusInParty" => PokerusRules.HasContagiousMember(state.Party) ? 1 : 0,
            "TryBufferWaldaPhrase" => BufferWaldaPhrase(),
            "TryGetWallpaperWithWaldaPhrase" => ResolveWaldaPhrase(),
            _ => throw new NotSupportedException("Unimplemented source special query: " + special)
        };
    }

    private CampaignServicesStateOwner WaldaOwner()
    {
        if (world.CurrentMap != "MAP_RUSTBORO_CITY_FLAT1_2F" || state.PlayerIdentity is null ||
            state.CampaignServices is not { } services)
            throw new InvalidOperationException("Walda's event requires campaign storage and player identity in her home.");
        return services;
    }

    private int BufferWaldaPhrase()
    {
        string phrase = WaldaOwner().Walda.Phrase;
        if (phrase.Length == 0) return 0;
        world.SetTextVariable("STR_VAR_1", phrase);
        return 1;
    }

    private int ResolveWaldaPhrase()
    {
        var services = WaldaOwner();
        services.Walda = services.Walda.TryPhrase((ushort)state.PlayerIdentity!.OriginalTrainerId);
        return services.Walda.Unlocked ? 1 : 0;
    }

    private int OpeningTrainerStars()
    {
        ValidateOpeningNurse();
        // This bounded opening has no contests, Frontier or Hall of Fame achievements.
        return 0;
    }
    public bool Execute(string execution,string special)
        => Execute(execution,special,"");

    public bool Execute(string execution,string special,string argument)
    {
        if (special is "IncrementWatchedTv002" or "GetMomOrDadStringForTVMessage")
            return ExecuteTelevision(special);
        if (IsDewfordTrendSpecial(special))
            return ExecuteDewfordTrend(special);
        if (special is "ScriptMultichoiceYesNoInfo002" or "ShowEasyChatScreen" or "ShowEasyChatProfile" or "EditDewfordTrend")
            return ExecuteEasyChat(execution, special);
        if(special is "BufferSurfMember002" or "BindSurfMember002" or "UseSurf002")return ExecuteSurf(execution,special);
        if(IsBerryPlotSpecial(special)) return ExecuteBerryPlot(execution,special,argument);
        if(special is "SavePlayerParty" or "LoadWallyZigzagoon" or "StartWallyTutorialBattle" or "LoadPlayerParty")
            return ExecuteWally(execution,special);
        if(special=="InitBirchState"){world.SetVar("VAR_BIRCH_STATE",0);return true;}
        if(special=="InitUnionRoom")
        {
            if(!SourceWhiteoutRules.IsStandardCenter(world.Maps.Find(world.CurrentMap)!))
                throw new NotSupportedException("Portable Union Room resume is represented only in standard Centers.");
            // src/link.c ShouldCheckForUnionRoom returns FALSE for PORTABLE.
            // Communication is additionally excluded by the approved maintenance gate.
            return true;
        }
        if(special.StartsWith("BufferSourceItem002:",StringComparison.Ordinal))
        {
            var args=special.Split(':');
            if(args.Length!=3 || args[1] is not("STR_VAR_1" or "STR_VAR_2" or "STR_VAR_3"))throw new InvalidDataException("Invalid source item-name buffer.");
            world.SetTextVariable(args[1],CampaignItemServices.Describe(ResolveSourceItem(args[2])).Name);
            return true;
        }
        if(special=="DrawSprayMenu002")return DrawSprayMenu(execution);
        if(special=="HandleSprayMenuChoice002"){HandleSprayMenuChoice();return true;}
        if(special=="FieldShowRegionMap")return ExecuteFieldRegionMap(execution);
        if (special == "OpenPokenavForTutorial") return Menus.Execute(execution, "PokenavTutorial");
        if (special == "ScriptMenu_CreateStartMenuForPokenavTutorial")
        {
            bool complete = Menus.Execute(execution, "PokenavStartTutorial");
            if (complete) _completedMenu = (execution, special, Menus.SourceMenuResult);
            return complete;
        }
        if (special == "CapturePlayerCoordinates")
        {
            var variables = argument.Split(',');
            if (variables.Length != 2 || variables.Any(name => !name.StartsWith("VAR_", StringComparison.Ordinal)))
                throw new InvalidDataException("Player coordinates require two variable targets.");
            world.SetVar(variables[0], world.Position.X);
            world.SetVar(variables[1], world.Position.Y);
            return true;
        }
        if (special is "AddSourcePokeBalls006" or "AddSourceGift008")
        {
            _completedMenu = (execution, special, ObtainSourceGift(special) ? 1 : 0);
            return true;
        }
        if (special=="BufferSourceItemBall002") { BufferItemBall(execution); return true; }
        if (special=="CommitSourceItemBall002") { CommitItemBall(execution); return true; }
        if (special == "SetUnlockedPokedexFlags")
        {
            if (world.CurrentMap != "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" ||
                !world.IsFreshNewGame || world.GetVar("VAR_BIRCH_LAB_STATE") != 4 ||
                !world.HasFlag("FLAG_SYS_POKEDEX_GET") || state.CampaignServices is null)
                throw new NotSupportedException("Pokédex link flags require the original post-rival lab event.");
            CampaignRewards.UnlockPokedex(state, world);
            return true;
        }
        if(special is "BedroomPC" or "PlayerPC" or "ScriptMenu_CreatePCMultichoice" or "ShowPokemonStorageSystemPC")
        {
            string service=special switch{"ScriptMenu_CreatePCMultichoice"=>"PCMain","ShowPokemonStorageSystemPC"=>"StorageMenu",_=>special};
            bool complete=Menus.Execute(execution,service);
            if(complete&&special=="ScriptMenu_CreatePCMultichoice")_completedMenu=(execution,special,Menus.SourceMenuResult);
            if(complete&&special=="BedroomPC")_pcScreen.TurnOff();
            return complete;
        }
        if(special=="DoPCTurnOnEffect"){_pcScreen.Start();return true;}
        if(special=="DoPCTurnOffEffect"){_pcScreen.TurnOff();return true;}
        const string shopPrefix = "Pokemart:";
        if (special.StartsWith(shopPrefix, StringComparison.Ordinal))
        {
            var stage = SourceShopCatalog.Select(world.CurrentMap, world.HasFlag);
            if (!special.AsSpan(shopPrefix.Length).SequenceEqual(stage.Label))
                throw new NotSupportedException($"{world.CurrentMap}/shop: The clerk does not match the active story stage.");

            var stock = world.Maps.Find(world.CurrentMap)?.StockForStage(stage.RequiredFlag);
            if (stock is null)
            {
                var operation = new EventOperation(EventOpCode.Special, special, Argument2: argument);
                stock = SourceCampaignServiceLowering.ReadPublishedPokemart(operation)
                    .Select(ItemCatalog.ResolveRuntimeId).ToArray();
            }
            return Menus.Execute(execution, "Mart", stock);
        }
        if(special.StartsWith("HardwareFade:",StringComparison.Ordinal))special="Fade:"+special[13..];
        if(special=="BufferLeadSpeciesName")
        {
            var mon=state.Party.Slots.OfType<PartyPokemon>().FirstOrDefault()??throw new InvalidOperationException("No source party member to buffer.");
            world.SetTextVariable("STR_VAR_1",SpeciesCatalog.Get(mon.Pokemon.Species).Name.ToUpperInvariant());return true;
        }
        if (special == "ChangePokemonNickname")
        {
            int slot = world.GetVar("VAR_0x8004");
            uint? identity = slot is >= 0 and < PartyState.MaxPartySize ? state.Party.Slots[slot]?.Personality : null;
            var result = _pokemonNaming.Continue(execution, identity);
            if (result == EventPokemonNamingStatus.Unavailable)
                throw new NotSupportedException("Nickname slot invalid.");
            if (result == EventPokemonNamingStatus.Waiting)
                return false;
            Darkness = 0;
            return true;
        }

        if (special == "DoWaldaNamingScreen")
        {
            if (_waldaNickname is null)
            {
                string phrase = WaldaOwner().Walda.Phrase;
                _waldaNickname = new(execution, -1, phrase) { Editor = new(waldaPhrase: phrase) };
                _waldaNamingDone = false;
                return false;
            }
            if (_waldaNickname.ExecutionId != execution)
                throw new InvalidOperationException("Nickname continuation owner changed.");
            if (!_waldaNamingDone)
                return false;
            _waldaNickname = null;
            Darkness = 0;
            return true;
        }
        if(special=="ChooseStarter"){bool complete=battle.ExecuteChooseStarter(execution);if(complete)Darkness=0;return complete;}
        if(special=="HealPlayerParty"){battle.HealParty();return true;}
        if (special is "StartPokemonCenterHeal" or "StartAuthoredCenterHeal")
        {
            int members = state.Party.Slots.OfType<PartyPokemon>().Count(mon => mon.Origin005?.IsEgg != true);
            MapPosition? counter = null;
            if (special == "StartPokemonCenterHeal")
                ValidateOpeningNurse();
            else
            {
                var map = world.Maps.Find(world.CurrentMap)!;
                var nurse = map.Objects.SingleOrDefault(actor => actor.LocalId == argument &&
                    actor.GraphicsId == "OBJ_EVENT_GFX_NURSE");
                if (nurse is null || map.Cell(nurse.X, nurse.Y + 2) is null)
                    throw new InvalidOperationException("The healing presentation needs a nurse with room for the counter.");
                if (members == 0)
                    return true;
                counter = new(map.Id, nurse.X, checked((ushort)(nurse.Y + 2)));
            }
            if (_healing is not null || fanfare.Snapshot?.TaskActive == true)
                throw new InvalidOperationException("Another source healing effect or fanfare is active.");
            _healing = new(execution, world.CurrentMap, members, counter);
            _healingCues = 0;
            return true;
        }
        if (special == "WaitAuthoredCenterHeal" && _healing is null)
            return true;
        if (special is "WaitPokemonCenterHeal" or "WaitAuthoredCenterHeal")
        {
            if (_healing is not { } healing || healing.ExecutionId != execution)
                throw new InvalidOperationException("The event does not own a healing field effect.");
            if (!healing.Complete) return false;
            _healing = null;
            return true;
        }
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
                if(special=="StartWallClock"){world.SetFlag("FLAG_SYS_CLOCK_SET");world.SetVar("VAR_DAYS",0);world.InitializeBerryTimeOrigin(clockState.MinutesOfDay);clockState.InitializeBerryTime();}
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
            foreach(var cell in map.Cells.Where(c=>world.EffectiveCell(map.Id,c.X,c.Y)!.Behavior==SourceSceneRules.TelevisionBehavior))world.ApplySourceMetatile((ushort)cell.X,(ushort)cell.Y,SourceSceneRules.TelevisionOffMetatile,true);
            return true;
        }
        if(special is "GetRivalSonDaughterString" or "GetPlayerBigGuyGirlString")
        {
            string key=special=="GetRivalSonDaughterString"?(world.PlayerGender==0?"Daughter":"Son"):(world.PlayerGender==0?"BigGuy":"BigGirl");
            world.SetTextVariable("STR_VAR_1",SourceSceneRules.Text(key));return true;
        }
        throw new NotSupportedException("Unimplemented source special: "+special);
    }
    public void Cancel(string execution)
    {
        ReleaseItemBall(execution);
        CancelEasyChat(execution);
        WallyTutorial.Cancel(execution);
        if (_completedMenu?.Owner == execution) _completedMenu = null;
        if (_healing?.ExecutionId == execution)
        {
            _healing.Cancel(execution);
            _healing = null;
        }
        AbortFieldRegionMap(execution);
        Menus.Abort(execution);if(_waldaNickname?.ExecutionId==execution)_waldaNickname=null;_pokemonNaming.Cancel(execution);clock.Abort(execution);battle.Cancel(execution);if(_fadeOwner==execution)_fadeOwner=null;Darkness=0;}
}
