namespace Emerald.Application;
public sealed record TruckSequenceSnapshot(long Tick,int Phase,int Timer,bool InputLocked,bool DoorOpen,float Darkness,int CameraX,int CameraY,int BoxTopY,int BoxLeftY,int BoxRightY);
/// <summary>Port of field_special_scene.c truck tasks. Audio remains an explicit presentation dependency.</summary>
public sealed class TruckSequence
{
    private static readonly int[] Horizontal=[0,0,0,0,0,0,0,0,1,2,2,2,2,2,2,-1,-1,-1,0];
    private long _tick;private int _phase,_timer,_driveTimer,_stopTimer,_stopVertical,_step,_x,_y,_top=3,_left=-3,_right;
    private bool _stopFinished,_settled;
    public TruckSequenceSnapshot Snapshot=>new(_tick,_phase,_timer,_phase<6,_phase==6,_phase<2?1:_phase==2?Math.Max(0,1-_timer/16f):0,_x,_y,_top,_left,_right);
    public static int Bob(int time)=>time%120==0?-1:time%10<=4?1:0;
    public static int BoxJump(int time)=>(time+120)%180==0?-1:0;
    public void Tick(bool paletteFadeActive=false)
    {
        _tick++;bool driving=_phase is 1 or 2,stopping=_phase==3;
        switch(_phase)
        {
            case 0:if(++_timer==90){_timer=0;_phase=1;}break;
            case 1:if(++_timer==150){_timer=0;_phase=2;}break;
            case 2:if(++_timer>300&&!paletteFadeActive){_timer=0;_phase=3;}break;
            case 3:if(_stopFinished){_timer=0;_phase=4;_x=_y=0;}break;
            case 4:if(++_timer==90){_timer=0;_phase=5;}break;
            case 5:if(++_timer==120){_phase=6;_top=3;_left=-3;_right=0;_x=_y=0;}break;
        }
        if(driving&&_phase is 1 or 2)
        {
            _top=3+BoxJump(_driveTimer+30)*4;_left=-3+BoxJump(_driveTimer)*2;_right=BoxJump(_driveTimer)*4;
            _driveTimer=(_driveTimer+1)%30000;_x=0;_y=Bob(_driveTimer);
        }
        if(stopping&&!_stopFinished)
        {
            if(!_settled)_stopVertical++;
            if(++_stopTimer>5){_stopTimer=0;_step++;}
            if(_step==Horizontal.Length){_stopFinished=true;return;}
            _x=Horizontal[_step];_y=_settled?0:Bob(_stopVertical);
            if(_settled){_top=3;_left=-3;_right=0;}
            else{_top=3+BoxJump(_stopVertical+30)*4;_left=-3+BoxJump(_stopVertical)*2;_right=BoxJump(_stopVertical)*4;}
            if(_x==2)_settled=true;
        }
    }
}
