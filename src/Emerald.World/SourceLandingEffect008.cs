namespace Emerald.World;

public sealed partial class NativeNpcState
{
    // Object-event runtime bit, reset by the original map/object lifetime.
    // Kept independently of an executor so successive held actions agree.
    internal bool LandingEffectDisabled008 {get;set;}
}

public sealed partial class WorldState
{
    internal bool PlayerLandingEffectDisabled008 {get;set;}
    public void ResetTransientActorFlags008()=>PlayerLandingEffectDisabled008=false;
}
