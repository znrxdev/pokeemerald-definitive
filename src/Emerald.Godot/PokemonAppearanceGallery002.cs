#if DEBUG
using System.Text.Json;
using Emerald.Application;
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
}
#endif
