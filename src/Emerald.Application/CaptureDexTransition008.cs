namespace Emerald.Application;

public sealed record CaptureDexFrame008(bool Dex, int Background, int Sprites, int X, int Y, bool Cry=false);

/// <summary>Transient projection of displaydexinfo/pokedex.c's palette and
/// sprite callbacks. Loading/DMA work has no emulated GBA cycle duration.</summary>
public sealed class CaptureDexTransition008
{
    public bool Entering {get;}
    public IReadOnlyList<CaptureDexFrame008> Frames {get;}
    public int CryTick {get;}

    public CaptureDexTransition008(bool entering)
    {
        Entering=entering;
        var frames=new List<CaptureDexFrame008>();
        void Fade(int start,int target,bool dex,bool onlyBackground)
        {
            var fade=new SourcePaletteFade005(start,target);
            do
            {
                int slide=entering?0:frames.Count;
                frames.Add(new(dex,fade.Background,onlyBackground?0:fade.Sprites,
                    entering?48:Math.Min(120,48+2*slide),entering?56:Math.Min(80,56+slide)));
                fade.Tick();
            } while(fade.Active);
        }
        if(entering)
        {
            Fade(0,16,false,false);
            Fade(16,0,true,false);
            CryTick=frames.Count;
            frames.Add(new(true,0,0,48,56,true));
        }
        else
        {
            // Caught-page exit fades only BG. Its OBJ callback keeps sliding
            // while the battle background returns. No sprite fade or reset.
            Fade(0,16,true,true);
            Fade(16,0,false,true);
            CryTick=-1;
        }
        Frames=frames.ToArray();
    }
}
