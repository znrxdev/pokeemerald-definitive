#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

/// <summary>Explicit render fixtures using the production overlay. No campaign
/// generation, save preparation or autonomous gameplay claim.</summary>
public partial class PokemonAppearanceGallery002 : Control
{
    public string Output {get;set;}="";
    public override async void _Ready()
    {
        try
        {
            if(Directory.Exists(Output))throw new IOException("Preserve prior appearance proof.");
            Directory.CreateDirectory(Output);
            var surface=new SubViewport{Size=new(240,160),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                RenderTargetClearMode=SubViewport.ClearMode.Always};AddChild(surface);
            var overlay=new BattleOverlay066();surface.AddChild(overlay);
            string? directions = OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith("--battle-sprite-roles=", StringComparison.Ordinal));
            if (directions is not null)
            {
                await VerifyBattleSpriteDirections(surface, overlay, directions.Split('=', 2)[1]);
                GetTree().Quit();
                return;
            }
            var rows=new List<object>();
            foreach(var species in SourceBattleAppearance002.Original.Where(row=>!row.Player))
            foreach(bool shiny in new[]{false,true})
            {
                var gender=species.Female?BattleDisplayGender001.Female:BattleDisplayGender001.Male;
                var snapshot=new CampaignBattleSnapshot("appearance-fixture",1,"Actions",0,true,0,0,"Choose an action.",
                    (SpeciesId)species.Species,(SpeciesId)species.Species,5,5,20,20,20,20,[],null,new Sfc32State(1,2,3,4,1))
                    {PlayerShiny002=shiny,OpponentShiny002=shiny,PlayerGender=gender,OpponentGender=gender,
                        PlayerName="PLAYER",OpponentName="OPPONENT"};
                overlay.Present(snapshot);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                string name=$"species-{species.Species}-female{species.Female}-shiny{shiny}.png";
                using var image=surface.GetTexture().GetImage();image.SavePng(Path.Combine(Output,name));
                rows.Add(new{species.Species,species.Female,Shiny=shiny,Image=name,Geometry=overlay.Geometry.ToArray(),snapshot.RandomState});
            }
            using var output=File.Open(Path.Combine(Output,"appearance-gallery002.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(output,new{Status="PASS_RENDER_COMPONENT_FIXTURE",Rows=rows,
                CappedFps=Engine.MaxFps,AutonomousGameplay="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }

    private async Task VerifyBattleSpriteDirections(SubViewport surface, BattleOverlay066 overlay, string mode)
    {
        if (mode is not ("built-in" or "local" or "legacy-form"))
            throw new ArgumentException("Expected built-in, local or legacy-form battle sprite fixture.");
        overlay.BattleFormCatalog = new();

        async Task Render(SpeciesId species, bool shiny = false)
        {
            string name = ReviewedMegaForms.Rules.FirstOrDefault(rule => rule.FormSpecies == species)?.FormData?.Name ??
                SpeciesCatalog.Get(species).Name;
            overlay.Present(new("battle-directions", 1, "Actions", 0, true, 0, 0, "Choose an action.",
                species, species, 16, 16, 32, 32, 32, 32, [], null, new Sfc32State(1, 2, 3, 4, 1))
            {
                PlayerGender = BattleDisplayGender001.Male,
                OpponentGender = BattleDisplayGender001.Male,
                PlayerShiny002 = shiny,
                OpponentShiny002 = shiny,
                PlayerName = name,
                OpponentName = name
            });
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        string? Resource(bool player)
        {
            var battlers = JsonSerializer.SerializeToElement(overlay.Geometry).EnumerateArray();
            var sample = battlers.Single(row => row.TryGetProperty("player", out var side) &&
                side.GetBoolean() == player &&
                row.GetProperty("kind").GetString() is "battler" or "battler-sprite-unavailable");
            return sample.TryGetProperty("resource", out var resource) ? resource.GetString() : null;
        }

        void Expect(string? back, string? front)
        {
            if (Resource(true) != back || Resource(false) != front)
                throw new InvalidOperationException($"Unexpected battle sprite roles. Back={Resource(true)}, front={Resource(false)}.");
        }

        await Render(SpeciesId.Grovyle);
        Expect(mode == "local" ? "user://battle-sprites/probe-back.png" : null, "res://PokedexOriginal002/species/253.png");
        using (var capture = surface.GetTexture().GetImage())
            if (capture.SavePng(Path.Combine(Output, "grovyle-battle.png")) != Error.Ok)
                throw new IOException("Unable to save the Grovyle battle viewport.");
        if (SpeciesPortraitTexture.Find(SpeciesId.Grovyle, BattleDisplayGender001.Male, false)?.ResourcePath !=
            "res://SummaryArt005/portrait-grovyle-shiny0.png")
            throw new InvalidOperationException("The Grovyle summary portrait was not preserved.");
        await Render(SpeciesId.Grovyle, shiny: true);
        Expect(mode == "local" ? "user://battle-sprites/probe-shiny-back.png" : null, null);
        foreach (var species in new[] { SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip, SpeciesId.Marshtomp })
        {
            await Render(species);
            string path = $"res://Battle066/{SourceBattleSpecies002.ArtKey(species)}";
            Expect(path + "-back.png", path + "-front.png");
        }

        if (mode is "local" or "legacy-form")
        {
            bool local = mode == "local";
            await Render((SpeciesId)935);
            Expect(local ? "user://battle-forms/935-back.png" : null,
                local ? "user://battle-forms/935-front.png" : "user://battle-forms/935.png");
            if ((overlay.BattleFormCatalog.Rules.Count != 0) != local)
                throw new InvalidOperationException("Mega activation depends on a directional player battle sprite.");
        }
        GD.Print("BATTLE_SPRITE_ROLES PASS " + mode);
    }
}
#endif
