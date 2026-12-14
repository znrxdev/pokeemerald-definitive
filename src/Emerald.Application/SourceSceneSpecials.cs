using Emerald.World;
using Emerald.Core;
namespace Emerald.Application;
public sealed record NicknameRequest(string ExecutionId,int Slot,string Current)
{
    public PokemonNicknameEditor005 Editor005 { get; init; } = new();
}
internal sealed partial class SourceSceneSpecials(WorldState world,WallClockSession clock,WorldClock clockState,StarterRescueSession battle,ApplicationGameState state, SourceSoundService sounds, SourceFanfareService067 fanfare,GameOptions options,NativeMovementScheduler? movement=null,EventDialogueService? dialogue=null,EventPokemonNicknameSession? pokemonNickname=null):ISourceSpecialService
{
    private readonly EventPokemonNicknameSession _pokemonNaming = pokemonNickname ?? new(state.Party);
    private NicknameRequest? _waldaNickname;
    public NicknameRequest? Nickname => _waldaNickname ?? _pokemonNaming.Request;
    public CampaignMenuSession001 Menus001 {get;}=new(state,()=>world.HasFlag("FLAG_ADVENTURE_STARTED"),(PlayerAvatar)world.PlayerGender,world.HasFlag,()=>world.PlayerName,()=>(PlayerAvatar)world.PlayerGender,()=>world.CurrentMap,world.GetVar)
    {
        SourceFanfare005=fanfare,SourceSounds005=sounds,SourceOptions005=options,FieldItems002=new(world,state,sounds),
        PokedexNaturalLight002 = () =>
        {
            using var header = System.Text.Json.JsonDocument.Parse(world.Maps.Find(world.CurrentMap)!.OriginalHeaderJson);
            return header.RootElement.GetProperty("map_type").GetString() is
                "MAP_TYPE_TOWN" or "MAP_TYPE_CITY" or "MAP_TYPE_ROUTE" or "MAP_TYPE_OCEAN_ROUTE";
        },
        PokedexPlayerMarker002 = () =>
        {
            var map = world.Maps.Find(world.CurrentMap)!;
            using var header = System.Text.Json.JsonDocument.Parse(map.OriginalHeaderJson);
            return PokedexHabitat002.PlayerMarker(header.RootElement.GetProperty("region_map_section").GetString()!,
                world.Position.X, world.Position.Y, map.Width, map.Height,
                header.RootElement.GetProperty("map_type").GetString() == "MAP_TYPE_INDOOR");
        }
    };
    private readonly SourcePcScreen001 _pcScreen001=new(world);
    private bool _waldaNamingDone;
    private (string Owner,string Special,int Result)? _completedMenu005;
    public int? TakeCompletedResult(string execution,string special)
    {
        if(_completedMenu005 is not {} result||result.Owner!=execution||result.Special!=special)return null;
        _completedMenu005=null;return result.Result;
    }
    public bool SubmitNickname(string owner,string? name)
    {
        if (_waldaNickname is not { } request)
            return _pokemonNaming.Submit(owner, name);
        if (request.ExecutionId != owner || _waldaNamingDone)
            return false;

        var services = WaldaOwner();
        string previous = services.Walda.Phrase;
        if (name is { Length: > WaldaWallpaper005.PhraseLength } || name?.Any(char.IsControl) == true)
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
        _completedMenu005 = (owner, "DoWaldaNamingScreen", result);
        _waldaNamingDone = true;
        return true;
    }
    private string? _fadeOwner;private string? _fade;private int _fadeTick;private float _fadeStart;
    public float Darkness{get;private set;}
    public void HoldWhiteoutBlack() => Darkness = 1;
    private PokemonCenterHealEffect005? _healing;
    private int _healingCues;
    public PokemonCenterHealSnapshot005? HealingSnapshot005 => _healing?.Snapshot;

    public void Tick(long tick)
    {
        TickEasyChat002();
        WallyTutorial002.Tick(tick);
        RegionMap008?.Tick();
        _pcScreen001.Tick();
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
        if (!SourceWhiteoutRules067.IsStandardCenter(world.Maps.Find(world.CurrentMap)!) || !world.IsFreshNewGame ||
            world.HasFlag("FLAG_SYS_POKEDEX_GET") && !(world.GetVar("VAR_BIRCH_LAB_STATE") == 5 &&
                world.HasFlag("FLAG_ADVENTURE_STARTED") && state.CampaignServices005?.Acquisition006?.GcnLinkFlags == 0x803F) ||
            world.GetVar("GAME_STAT_GAME_STAT_ENTERED_HOF") != 0 ||
            state.Party.Count == 0)
            throw new NotSupportedException("The standard Center nurse requires a represented early-campaign party.");
    }

    public int Query(string execution, string special)
    {
        if (special is "SourceItemBallId002" or "SourceItemBallAmount002" or "SourceItemBallSpace002" or "SourceItemBallPocket002")
            return QueryItemBall002(execution,special);
        if(special.StartsWith("CheckSourceItem002:",StringComparison.Ordinal) ||
            special.StartsWith("RemoveSourceItem002:",StringComparison.Ordinal))return SourceBagQuery002(special);
        return special switch
        {
            "GetMartEmployeeObjectEventId" => QuestionnaireClerk002(),
            "CheckSurfParty002"=>CheckSurfParty002(),
            "PlayerHasBerries" or "PlayerHasMulch" or "CanWaterBerryPlot"=>QueryBerryPlot002(execution,special),
            "GetLastUsedSprayType"=>world.GetVar("VAR_REPEL_STEP_COUNT")<0x8000?114:
                throw new NotSupportedException("Lures require their verified field encounter contract."),
            "GetNumberSprayStrength"=>AvailableSprays002().Length,
            "GetSprayId"=>(ushort)AvailableSprays002().FirstOrDefault(),
            "CountPlayerTrainerStars" => OpeningTrainerStars(),
            "PlayerNotAtTrainerHillEntrance" => world.CurrentMap == "MAP_TRAINER_HILL_ENTRANCE" ? 0 : 1,
            // Effective PORTABLE link.c disables the wireless discovery backend.
            "BufferUnionRoomPlayerName" => 0,
            "IsStarterInParty" => state.Party.Slots.Any(mon => mon?.Pokemon.Species ==
                StarterRescueSession.SpeciesForChoice(world.GetVar("VAR_STARTER_MON"))) ? 1 : 0,
            "IsPokerusInParty" => state.Party.Slots.Any(mon => (mon?.Pokerus.GetValueOrDefault() & 0xF) > 0) ? 1 : 0,
            "TryBufferWaldaPhrase" => BufferWaldaPhrase(),
            "TryGetWallpaperWithWaldaPhrase" => ResolveWaldaPhrase(),
            _ => throw new NotSupportedException("Unimplemented source special query: " + special)
        };
    }

    private CampaignServicesStateOwner005 WaldaOwner()
    {
        if (world.CurrentMap != "MAP_RUSTBORO_CITY_FLAT1_2F" || state.PlayerIdentity is null ||
            state.CampaignServices005 is not { } services)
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
            return ExecuteTelevision002(special);
        if (special is "ScriptMultichoiceYesNoInfo002" or "ShowEasyChatScreen" or "ShowEasyChatProfile")
            return ExecuteEasyChat002(execution, special);
        if(special is "BufferSurfMember002" or "BindSurfMember002" or "UseSurf002")return ExecuteSurf002(execution,special);
        if(IsBerryPlotSpecial002(special)) return ExecuteBerryPlot002(execution,special,argument);
        if(special is "SavePlayerParty" or "LoadWallyZigzagoon" or "StartWallyTutorialBattle" or "LoadPlayerParty")
            return ExecuteWally002(execution,special);
        if(special=="InitBirchState"){world.SetVar("VAR_BIRCH_STATE",0);return true;}
        if(special=="InitUnionRoom")
        {
            if(!SourceWhiteoutRules067.IsStandardCenter(world.Maps.Find(world.CurrentMap)!))
                throw new NotSupportedException("Portable Union Room resume is represented only in standard Centers.");
            // src/link.c ShouldCheckForUnionRoom returns FALSE for PORTABLE.
            // Communication is additionally excluded by the approved maintenance gate.
            return true;
        }
        if(special.StartsWith("BufferSourceItem002:",StringComparison.Ordinal))
        {
            var args=special.Split(':');
            if(args.Length!=3 || args[1] is not("STR_VAR_1" or "STR_VAR_2" or "STR_VAR_3"))throw new InvalidDataException("Invalid source item-name buffer.");
            world.SetTextVariable(args[1],CampaignItemServices001.Describe(ResolveSourceItem002(args[2])).Name);
            return true;
        }
        if(special=="DrawSprayMenu002")return DrawSprayMenu002(execution);
        if(special=="HandleSprayMenuChoice002"){HandleSprayMenuChoice002();return true;}
        if(special=="FieldShowRegionMap")return ExecuteFieldRegionMap008(execution);
        if (special is "AddSourcePokeBalls006" or "AddSourceGift008")
        {
            _completedMenu005 = (execution, special, ObtainSourceGift008(special) ? 1 : 0);
            return true;
        }
        if (special=="BufferSourceItemBall002") { BufferItemBall002(execution); return true; }
        if (special=="CommitSourceItemBall002") { CommitItemBall002(execution); return true; }
        if (special == "SetUnlockedPokedexFlags")
        {
            if (world.CurrentMap != "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" ||
                !world.IsFreshNewGame || world.GetVar("VAR_BIRCH_LAB_STATE") != 4 ||
                !world.HasFlag("FLAG_SYS_POKEDEX_GET") || state.CampaignServices005 is not { } services)
                throw new NotSupportedException("Pokédex link flags require the original post-rival lab event.");
            services.Acquisition006 ??= CampaignAcquisitionState006.LegacyAtPokedexGift();
            services.Acquisition006.ReceiveSourcePokedex();
            return true;
        }
        if(special is "BedroomPC" or "PlayerPC" or "ScriptMenu_CreatePCMultichoice" or "ShowPokemonStorageSystemPC")
        {
            string service=special switch{"ScriptMenu_CreatePCMultichoice"=>"PCMain","ShowPokemonStorageSystemPC"=>"StorageMenu",_=>special};
            bool complete=Menus001.Execute(execution,service);
            if(complete&&special=="ScriptMenu_CreatePCMultichoice")_completedMenu005=(execution,special,Menus001.SourceMenuResult005);
            if(complete&&special=="BedroomPC")_pcScreen001.TurnOff();
            return complete;
        }
        if(special=="DoPCTurnOnEffect"){_pcScreen001.Start();return true;}
        if(special=="DoPCTurnOffEffect"){_pcScreen001.TurnOff();return true;}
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
                stock = SourceCampaignServiceLowering001.ReadPublishedPokemart(operation)
                    .Select(ItemCatalog.ResolveRuntimeId).ToArray();
            }
            return Menus001.Execute(execution, "Mart", stock);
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
                _waldaNickname = new(execution, -1, phrase) { Editor005 = new(waldaPhrase: phrase) };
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
        if (special == "StartPokemonCenterHeal")
        {
            ValidateOpeningNurse();
            if (_healing is not null || fanfare.Snapshot?.TaskActive == true)
                throw new InvalidOperationException("Another source healing effect or fanfare is active.");
            _healing = new(execution, world.CurrentMap,
                state.Party.Slots.OfType<PartyPokemon>().Count(mon => mon.Origin005?.IsEgg != true));
            _healingCues = 0;
            return true;
        }
        if (special == "WaitPokemonCenterHeal")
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
                if(special=="StartWallClock"){world.SetFlag("FLAG_SYS_CLOCK_SET");world.SetVar("VAR_DAYS",0);world.InitializeBerryTimeOrigin(clockState.MinutesOfDay);clockState.InitializeBerryTime002();}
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
    public void Cancel(string execution)
    {
        ReleaseItemBall002(execution);
        CancelEasyChat002(execution);
        WallyTutorial002.Cancel(execution);
        if (_completedMenu005?.Owner == execution) _completedMenu005 = null;
        if (_healing?.ExecutionId == execution)
        {
            _healing.Cancel(execution);
            _healing = null;
        }
        AbortFieldRegionMap008(execution);
        Menus001.Abort(execution);if(_waldaNickname?.ExecutionId==execution)_waldaNickname=null;_pokemonNaming.Cancel(execution);clock.Abort(execution);battle.Cancel(execution);if(_fadeOwner==execution)_fadeOwner=null;Darkness=0;}
}
