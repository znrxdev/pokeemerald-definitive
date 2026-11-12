namespace Emerald.Application;

/// <summary>palette.c normal alternating fade, including its five finishing updates.</summary>
public sealed class SourcePaletteFade005
{
    private readonly int _target,_delta;
    private readonly bool _simultaneous;
    private int _coefficient,_finishing=-1;
    private bool _sprite=true;
    public bool Active {get;private set;}=true;
    public int Background {get;private set;}
    public int Sprites {get;private set;}
    public int Updates {get;private set;}

    public SourcePaletteFade005(int start,int target,int delay=0,bool simultaneous=false)
    {
        if(start is <0 or >16||target is <0 or >16||delay>0||delay< -2)
            throw new ArgumentOutOfRangeException(nameof(start),"Only the verified zero to -2 palette fades are supported.");
        Background=Sprites=_coefficient=start;
        _target=target;_delta=2-delay;
        _simultaneous=simultaneous;
        if (simultaneous)
        {
            if (_coefficient == _target) _finishing = 0;
            else _coefficient += Math.Sign(_target - _coefficient) * Math.Min(_delta, Math.Abs(_target - _coefficient));
        }
        // BeginNormalPaletteFade invokes the initial BG update synchronously.
    }

    public bool Tick()
    {
        if(!Active)return false;
        Updates++;
        if(_finishing>=0)
        {
            if(++_finishing==5)Active=false;
            return true;
        }
        if (_simultaneous)
        {
            // FadeScreen's synchronous initial update already advanced y.
            // The following CB2 update skips, then both banks update together.
            if (!_sprite)
            {
                Background = Sprites = _coefficient;
                if (_coefficient == _target) _finishing = 0;
                else _coefficient += Math.Sign(_target - _coefficient) * Math.Min(_delta, Math.Abs(_target - _coefficient));
            }
            _sprite = !_sprite;
            return true;
        }
        if(_sprite)
        {
            Sprites=_coefficient;
            if(_coefficient==_target)_finishing=0;
            else _coefficient+=Math.Sign(_target-_coefficient)*Math.Min(_delta,Math.Abs(_target-_coefficient));
        }
        else Background=_coefficient;
        _sprite=!_sprite;
        return true;
    }

    public static byte BlendChannel(byte component,int coefficient,byte target5=0)
    {
        if(coefficient is <0 or >16)throw new ArgumentOutOfRangeException(nameof(coefficient));
        if (target5 > 31) throw new ArgumentOutOfRangeException(nameof(target5));
        int rgb5=((component>>3)*(16-coefficient)+target5*coefficient)>>4;
        return (byte)((rgb5<<3)|(rgb5>>2));
    }
}
