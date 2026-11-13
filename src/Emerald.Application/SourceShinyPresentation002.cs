namespace Emerald.Application;

public readonly record struct SourceShinyStar002(int Ordinal,int Size,int X,int Y);
public sealed record SourceShinyEffectView002(int Actor,int Frame);

/// <summary>battle_anim_throw.c Task_ShinyStars and its sprite callbacks.
/// Frame zero is the controller call to TryShinyAnimation. CB2 builds OAM
/// before RunTasks: a star created at60 is first drawn at61, not60. The compact
/// gate assumes particles clear once and cannot reappear during this singles
/// entry. Concurrent emitters require an explicit eligible-task schedule.</summary>
public static class SourceShinyPresentation002
{
    public const int InitialWait=60,SpawnInterval=4,StarCount=5;
    public const string Sound="SE_SHINY";
    public static int FirstSpawn(int particlesClearFrame=0)=>Math.Max(InitialWait,particlesClearFrame);
    public static int ControllerReadyFrame(int particlesClearFrame=0)=>FirstSpawn(particlesClearFrame)+34;
    public static int RenderEndFrame(int particlesClearFrame=0)=>FirstSpawn(particlesClearFrame)+38;

    public static IReadOnlyList<SourceShinyStar002> Stars(int frame,int particlesClearFrame=0)
    {
        if(frame<0)return [];
        var stars=new List<SourceShinyStar002>(10);
        for(int index=0;index<StarCount;index++)
        {
            int age=frame-(FirstSpawn(particlesClearFrame)+SpawnInterval*index+1);
            int size=index==0?16:8;
            if(age is >=0 and <=20)
                stars.Add(new(2*index,size,CaptureVisual006.Sin(12*age,24),CaptureVisual006.Sin(12*age+64,24)));
            // Four invisible sprite callbacks. The thirteenth translation
            // exceeds32 and destroys the sprite before that frame's OAM.
            if(age is >=4 and <=15)
                stars.Add(new(2*index+1,size,-32+5*(age-3),32-5*(age-3)));
        }
        return stars.AsReadOnly();
    }
}
