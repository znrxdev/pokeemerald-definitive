using Godot;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;
using File = System.IO.File;

public partial class TraversalHost
{
    /// <summary>Verifica la presentación con datos fijos sin resolver turnos en la sesión activa.</summary>
    private async void RunBattlePresentationPlaytest()
    {
        _ready = false;
        _finishing = true;
        try
        {
            if (_evidence is null || _trainerOverlay is null)
                throw new InvalidOperationException("Fresh evidence directory required.");
            Directory.CreateDirectory(_evidence);
            string State() => JsonSerializer.Serialize(new
            {
                party = _session.Party.Snapshot(),
                random = _session.GameState.RandomState,
                money = _session.GameState.Wallet.Money
            });
            string before = State();
            var moves = new[] { MoveId.QuickAttack, MoveId.ThunderPunch, MoveId.DoubleIronBash, MoveId.Absorb }
                .Select((id, index) =>
                {
                    var move = MoveCatalog.Get(id);
                    byte remaining = index == 2 ? (byte)0 : move.Pp;
                    return new CampaignMoveView(id, move.Name, remaining, move.Pp) { Type = move.Type };
                }).ToArray();
            CampaignBattleSnapshot Sample(SpeciesId player, SpeciesId opponent, ushort hp, ushort maximum, int move) => new(
                "UI_FIXTURE_NOT_GAMEPLAY", 1, "Moves", 0, true, 0, move, "A shared view of the current battle.", player, opponent,
                100, 84, hp, maximum, 91, 133, moves, null, _session.GameState.RandomState)
            {
                PlayerExperience = new(1000000, 1000000, 1000000, true),
                PlayerGender = BattleDisplayGender001.Male,
                OpponentGender = BattleDisplayGender001.Female
            };
            var first = Sample(SpeciesId.Treecko, SpeciesId.Wurmple, 73, 73, 0) with
            {
                PlayerLevel = 30,
                OpponentLevel = 4,
                OpponentHp = 17,
                OpponentMaxHp = 17,
                PlayerExperience = new(23027, 21760, 24294, false)
            };
            var cases = new[]
            {
                ("treecko-wurmple-high", first),
                ("tall-marshtomp-wide-wingull-mid", Sample(SpeciesId.Marshtomp,SpeciesId.Wingull,120,240,1) with { PlayerLevel=30,PlayerExperience=new(24293,21760,24294,false),PlayerStatus=PrimaryStatusCondition.Paralysis,PlayerName="WWWWWWWWWWWW" }),
                ("wide-carvanha-large-marshtomp-critical", Sample(SpeciesId.Carvanha,SpeciesId.Marshtomp,9,333,2) with { PlayerLevel=30,PlayerExperience=new(21761,21760,24294,false),PlayerStatus=PrimaryStatusCondition.Poison,OpponentStatus=PrimaryStatusCondition.Burn }),
                ("transparent-padding-actions",Sample(SpeciesId.Shroomish,SpeciesId.Duskull,60,60,3) with { Phase="Actions",ActionSelection=2,OpponentGender=BattleDisplayGender001.Genderless }),
                ("four-real-choice-labels",first with { Phase="Party",Choices=new[]{"Marshtomp 140/210","Carvanha 9/333","Shroomish 60/60","Wingull 91/133"},ChoiceSelection=3 }),
                ("dynamic-message",first with { Phase="Message",Message="The turn has resolved. Choose your next action." }),
                ("saved-name-glyph-fallback",first with { PlayerName="ÁrbolΩ",PlayerStatus=PrimaryStatusCondition.Burn }),
                ("original-reference-card-12-of-36",first with { PlayerLevel=13,PlayerHp=12,PlayerMaxHp=36,PlayerExperience=new(1524,1261,1612,false) }),
                ("rival-treecko-centered",Sample(SpeciesId.Mudkip,SpeciesId.Treecko,28,28,0) with { Phase="Actions",PlayerLevel=9,OpponentLevel=5,OpponentHp=19,OpponentMaxHp=19 }),
                ("source-pond-field",first with { Terrain002=CampaignBattleTerrain002.Pond,Player=SpeciesId.Mudkip,Opponent=SpeciesId.Wingull }),
                ("source-water-field",first with { Terrain002=CampaignBattleTerrain002.Water,Player=SpeciesId.Mudkip,Opponent=SpeciesId.Wingull }),
                ("source-tentacool-marill",first with { Terrain002=CampaignBattleTerrain002.Water,Player=(SpeciesId)183,Opponent=(SpeciesId)72 }),
                ("source-pelipper-goldeen-male",first with { Terrain002=CampaignBattleTerrain002.Pond,Player=(SpeciesId)279,Opponent=(SpeciesId)118,OpponentGender=BattleDisplayGender001.Male }),
                ("source-pelipper-goldeen-female",first with { Terrain002=CampaignBattleTerrain002.Pond,Player=(SpeciesId)279,Opponent=(SpeciesId)118 }),
                ("source-goldeen-female-back",first with { Terrain002=CampaignBattleTerrain002.Pond,Player=(SpeciesId)118,PlayerGender=BattleDisplayGender001.Female,Opponent=(SpeciesId)279 })
            }.Concat(new ushort[] { 72, 118, 183, 279 }.Select(id =>
                ($"source-capture-dex-{id}", first with
                {
                    Terrain002 = CampaignBattleTerrain002.Water,
                    Opponent = (SpeciesId)id,
                    CaptureDex006 = (SpeciesId)id
                })))
                .ToArray();
            // Warm up and sample actual rendered frames, rather than labelling a cap as measured FPS.
            for (int i = 0; i < 32; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var intervals = new List<double>();
            ulong previous = Time.GetTicksUsec();
            for (int i = 0; i < 32; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                intervals.Add((now - previous) / 1000.0);
                previous = now;
            }
            var results = new List<object>();
            var menuArt = new SourceMenuArt001();
            foreach (var (name, snapshot) in cases)
            {
                _trainerOverlay.Present(snapshot);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var geometry = JsonSerializer.SerializeToElement(_trainerOverlay.Geometry);
                var violations = geometry.EnumerateArray()
                    .Where(row => !ValidBattleGeometry(row, menuArt))
                    .ToArray();
                if (snapshot == first && _trainerOverlay.MoveInfoKey013 is not null &&
                    !geometry.EnumerateArray().Any(row => row.GetProperty("kind").GetString() == "moveInfoHint"))
                    throw new InvalidOperationException("The move information key was not displayed.");
                if (violations.Length > 0)
                    throw new InvalidOperationException($"Visual geometry failed: {name} {JsonSerializer.Serialize(violations)}");
                _viewport.GetTexture().GetImage().SavePng(Path.Combine(_evidence, name + "-view.png"));
                if (name == cases[0].Item1)
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_evidence, name + "-window.png"));
                results.Add(new
                {
                    name,
                    snapshot,
                    geometry,
                    status = "PASS",
                    evidence = "VISUAL_FIXTURE_NOT_GAMEPLAY"
                });
            }
            _trainerOverlay.ShowSafeAreas = true;
            _trainerOverlay.Present(first);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            _viewport.GetTexture().GetImage().SavePng(Path.Combine(_evidence, "safe-areas-view.png"));
            bool unchanged = before == State();
            if (!unchanged)
                throw new InvalidOperationException("Visual fixture changed owned game state.");
            File.WriteAllText(Path.Combine(_evidence, "presentation-result.json"), JsonSerializer.Serialize(new
            {
                status = "PASS",
                kind = "VISUAL_FIXTURE_NOT_GAMEPLAY",
                maxFps = Engine.MaxFps,
                observedFps = Engine.GetFramesPerSecond(),
                sampleMeanFps = 1000.0 / intervals.Average(),
                renderFrameIntervalsMs = intervals,
                logicalSize = new[] { 240, 160 },
                presentationScale = 3,
                appStateUnchanged = unchanged,
                clipping = _trainerOverlay.ClipContents,
                results
            }, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print("BATTLE_PRESENTATION001 PASS visual fixtures; no gameplay claim");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private static bool ValidBattleGeometry(JsonElement row, SourceMenuArt001 menuArt)
    {
        int Number(string name) => row.GetProperty(name).GetInt32();
        bool Flag(string name) => row.GetProperty(name).GetBoolean();

        return row.GetProperty("kind").GetString() switch
        {
            "battler" => Flag("withinSafeArea") && !Flag("intersectsCommands") && Number("nativeScale") == 1
                && Number("intentionalForegroundOcclusion") == (Flag("player") ? 2 : 0),
            "text" => Flag("withinScreen") && Number("measured") <= Number("budget"),
            "hud" => Number("measuredName") <= Number("nameWidth"),
            "action" => Flag("withinActionWindow") && Number("index") is >= 0 and <= 3,
            "actionWindows" => BattleLayout001.Commands.Contains(row.GetProperty("prompt").Deserialize<BattleRect>())
                && BattleLayout001.Commands.Contains(row.GetProperty("options").Deserialize<BattleRect>())
                && row.GetProperty("options").GetProperty("X").GetInt32() == BattleLayout001.ActionMenu.X,
            "moveCell" => Flag("withinWindow") && Number("index") is >= 0 and <= 3
                && (!Flag("selected") || Flag("occupied")),
            "moveInfoHint" => MoveInfoKeyFits(row, menuArt),
            "continueArrow" => Number("sourceY") is >= 0 and <= 8,
            _ => false
        };
    }

    private static bool MoveInfoKeyFits(JsonElement row, SourceMenuArt001 menuArt)
    {
        string? label = row.GetProperty("label").GetString();
        string? key = row.GetProperty("key").GetString();
        if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(key))
            return false;

        var cap = row.GetProperty("keycap");
        var bounds = new BattleRect(cap.GetProperty("x").GetInt32(), cap.GetProperty("y").GetInt32(),
            cap.GetProperty("width").GetInt32(), cap.GetProperty("height").GetInt32());

        // Los glifos de la fuente pequeña tienen cuatro filas transparentes encima de la tinta.
        const int blankRows = 4;
        const int inkHeight = 7;
        int width = menuArt.Measure(label, "small");
        var ink = new BattleRect(row.GetProperty("keyLeft").GetInt32(),
            row.GetProperty("keyTop").GetInt32() + blankRows, width, inkHeight);
        return bounds == new BattleRect(6, 78, 14, 7) && bounds.Contains(ink) && width > 0
            && label == BattleLayout001.Fit(key.ToUpperInvariant(), bounds.Width - 1, text => menuArt.Measure(text, "small"));
    }
}
