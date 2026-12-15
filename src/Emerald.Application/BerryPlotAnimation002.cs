using Emerald.Core;

namespace Emerald.Application;

public sealed record BerryVisualState002(byte Berry,BerryStage Stage,int FrameTick,bool Visible,bool Sparkling,int? EffectTick);

/// <summary>The source object's animation callback owns its temporary frame
/// and sparkle flag. Persistent growth stays in WorldState.</summary>
internal sealed class BerryPlotAnimation002
{
    private byte _berry;
    private BerryStage _stage;
    private int _animationNumber,_frameTick,_phase,_phaseTick;
    private int? _effectTick;
    private bool _justPicked;

    internal BerryPlotAnimation002(BerryTreeState plot)=>SetGraphics(plot);
    internal void JustPicked()=>_justPicked=true;
    internal BerryVisualState002 Snapshot=>new(_berry,_stage,_frameTick,
        _stage!=BerryStage.Empty && (_phase==0 || (_phaseTick&2)==0),_phase!=0,_effectTick);

    internal static int CycleTicks(BerryStage stage)=>stage switch
    {
        BerryStage.Planted=>32, BerryStage.Sprouted=>64, BerryStage.Taller=>96,
        BerryStage.Flowering=>128, BerryStage.Ripe=>192, _=>0
    };

    private void SetGraphics(BerryTreeState plot)
    {
        _berry=plot.Berry;
        _stage=plot.Stage;
        _frameTick=0;
        if(plot.Stage!=BerryStage.Empty) _animationNumber=(int)plot.Stage-1;
    }

    internal void Tick(BerryTreeState plot)
    {
        if(_effectTick is {} effect) _effectTick=effect+1<192?effect+1:null;
        if(_phase!=0)
        {
            if(++_phaseTick<=64) return;
            if(_phase==1)
            {
                SetGraphics(plot);
                // The source callback enters phase two in this same tick.
                _phase=2;
                _phaseTick=1;
                return;
            }
            _phase=0;
            _phaseTick=0;
        }
        else if(_stage!=BerryStage.Empty && ++_frameTick<CycleTicks(_stage)) return;

        if(plot.Stage==BerryStage.Empty)
        {
            if(!_justPicked && _animationNumber==(int)BerryStage.Flowering)
            {
                _effectTick=0;
                _animationNumber=0;
            }
            SetGraphics(plot);
            return;
        }
        if(_animationNumber!=(int)plot.Stage-1)
        {
            _phase=1;
            _phaseTick=1;
            _effectTick=0;
            _frameTick=Math.Max(0,CycleTicks(_stage)-1);
            _justPicked=false;
            return;
        }
        SetGraphics(plot);
    }
}
