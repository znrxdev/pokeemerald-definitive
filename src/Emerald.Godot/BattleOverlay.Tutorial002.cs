using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private Texture2D? _tutorialBack002;
    private void DrawTutorialTrainer002()
    {
        if(_snapshot is not {CatchTutorial002:true,PlayerTrainerSymbol002:"TRAINER_PIC_WALLY"} view)return;
        var clip=Visual003?.Event;int t=Visual003?.Tick??0;
        int centerX=80,centerY=80,frame=3;
        if(clip?.Kind==BattleVisualKind003.WildEntrance)centerX+=240-Math.Min(120,t)*2;
        else if(clip?.MessageTag008=="WallyWild") { }
        else if(clip is {Kind:BattleVisualKind003.SendOut,Actor:0})
        {
            if(t>=50)return;
            centerX-=t*120/50;frame=SourceWallyPresentation002.BackFrame(t);
        }
        else if(clip is {Kind:BattleVisualKind003.TrainerEntrance,Actor:0})centerX-=96-Math.Min(48,t)*2;
        else if(clip?.Kind==BattleVisualKind003.SceneReveal)return;
        else if(!view.PlayerTrainerStanding002)return;
        if(clip?.Kind==BattleVisualKind003.Capture)frame=SourceWallyPresentation002.BackFrame(t);
        _tutorialBack002??=GD.Load<Texture2D>(SourceWallyPresentation002.Resource)
            ??throw new InvalidDataException("Original Wally back is unavailable.");
        DrawTextureRectRegion(_tutorialBack002,new(centerX-32,centerY-32,64,64),new(0,frame*64,64,64));
        _geometry.Add(new{kind="tutorialTrainer",symbol=view.PlayerTrainerSymbol002,frame,centerX,centerY,
            originalResource=SourceWallyPresentation002.Resource});
    }
    private int PlayerHudSlide002()
    {
        if(Visual003 is not {Snapshot.CatchTutorial002:true,Event:{Kind:BattleVisualKind003.SendOut,Actor:0}} sample)return 0;
        int elapsed=sample.Tick-(SourceWallyPresentation002.SendOutTicks-SourceWallyPresentation002.HealthboxSlideSteps);
        return Math.Clamp(115-Math.Max(0,elapsed)*5,0,115);
    }
}
