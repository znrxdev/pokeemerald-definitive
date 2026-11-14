#if DEBUG
using System.Text.Json;
using Godot;

/// <summary>Actual PC/battle pixels through the shared integer sampler.
/// This is a renderer component proof, not a battle or campaign fixture.</summary>
public partial class AffineSamplingGallery002 : Node
{
    public string Output { get; set; } = "";
    public bool CrossMatrices002 {get;set;}
    public override void _Ready()
    {
        try
        {
            if (Directory.Exists(Output)) throw new IOException("Preserve prior sampling proof.");
            Directory.CreateDirectory(Output);
            var rows = new List<object>();
            const string icon = "res://NicknameOriginal005/icon-280.png";
            const string mon = "res://Battle066/zigzagoon-front.png";
            void Sample(string name,string resource,int sourceSize,int canvas,int pa,int pd,int pb=0,int pc=0)
            {
                using var original = GD.Load<Texture2D>(resource).GetImage();
                using var result = NativeObjAffineSampler002.Raster(original,sourceSize,sourceSize,canvas,canvas,pa,pb,pc,pd);
                string file=name+".png";result.SavePng(Path.Combine(Output,file));
                rows.Add(new { Name=name,Resource=resource,SourceSize=sourceSize,Canvas=canvas,PA=pa,PB=pb,PC=pc,PD=pd,Image=file });
            }
            if(CrossMatrices002)
            {
                int[] pa=[256,255,255,255,254,254,253,252,251];
                int[] pb=[0,7,13,19,26,32,38,44,50];
                for(int j=0;j<pa.Length;j++)Sample("dip-"+j,mon,64,128,pa[j],pa[j],pb[j],-pb[j]);
            }
            else
            {
            foreach (int scale in new[] {256,240,224,208,192,176,160,144,128,112,96,80,64,48,32,16})
                Sample("pc-"+scale,icon,32,32,65536/scale,65536/scale);
            Sample("identity64",mon,64,64,256,256);
            Sample("identity128",mon,64,128,256,256);
            Sample("stretch173",mon,64,128,272,173);
            Sample("stretch187",mon,64,128,271,187);
            Sample("stretch209",mon,64,128,272,209);
            }
            using var output = System.IO.File.Open(Path.Combine(Output,"affine-sampling002.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(output,new { Status="PASS_SAMPLER_COMPONENT",Rows=rows,
                Scope="Shared PC sampler, original images, direct OBJ coefficients. No Battle affine family admitted by this probe." },
                new JsonSerializerOptions { WriteIndented=true });
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString());GetTree().Quit(1); }
    }
}
#endif
