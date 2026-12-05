using Godot;
using Emerald.Application;
using Emerald.Battle;

public partial class BattleOverlay066
{
    private readonly Dictionary<string,Texture2D> _effects003=[];
    private readonly NativePaletteCache008 _waterWavePalette002 = new();
    private Texture2D Effect003(string name)
    {
        if(!_effects003.TryGetValue(name,out var texture))_effects003[name]=texture=GD.Load<Texture2D>("res://BattleAnimations003/"+name+".png")??throw new InvalidDataException("Original battle effect missing: "+name);
        return texture;
    }
    private static Vector2 Anchor003(int actor)=>actor==0?new(53,85):new(BattleLayout001.OpponentPlatform.X+BattleLayout001.OpponentPlatform.Width/2,48);
    private void Particle003(string name,Vector2 position,int width,int height,int frame=0,float alpha=1,float scale=1)
    {
        var texture=Effect003(name);int columns=Math.Max(1,texture.GetWidth()/width),rows=Math.Max(1,texture.GetHeight()/height);frame=Math.Clamp(frame,0,columns*rows-1);
        var source=new Rect2(frame%columns*width,frame/columns*height,width,height);
        DrawTextureRectRegion(texture,new(position-new Vector2(width,height)*scale/2,new Vector2(width,height)*scale),source,new Color(1,1,1,alpha));
    }
    private (Vector2 Offset,float Scale,float Alpha,float Crop) BattlerTransform003(int actor)
    {
        var reaction = Visual003?.Knockout002?.LastOrDefault(view => view.Reaction.Actor == actor &&
            view.Reaction.AnimationStatus == "SOURCE_CALLBACK_AVAILABLE");
        var pose = reaction?.Reaction.At(reaction.Tick);
        var reactionOffset = pose is { } native ? new Vector2(native.X, native.Y) : Vector2.Zero;
        if(Visual003?.Event is not{} e)return(reactionOffset,1,1,1);
        if (e.NativeGust110)
        {
            int x = actor == (e.Actor ^ 1) ? SourceGustPresentation110.At(Visual003.Tick).TargetX : 0;
            return (new Vector2(x, 0) + reactionOffset, 1, 1, 1);
        }
        if (e.Kind is BattleVisualKind003.BideCharge or BattleVisualKind003.BideRelease)
        {
            var frame = BidePresentation.At(e.Kind == BattleVisualKind003.BideRelease, Visual003.Tick);
            int x = actor == e.Actor ? frame.AttackerX * (e.Actor == 0 ? 1 : -1) : frame.TargetX;
            return (new Vector2(x, 0) + reactionOffset, 1, 1, 1);
        }
        if (e.AnimatesPursuit)
        {
            int x = actor == (e.Actor ^ 1) ? PursuitPresentation.At(Visual003.Tick, e.PursuitOnSwitch).TargetX : 0;
            return (new Vector2(x, 0) + reactionOffset, 1, 1, 1);
        }
        if(e.NativeTackle104)
        {
            var frame=SourceTacklePresentation104.At(Visual003.Tick,e.Actor);
            return(new Vector2(actor==e.Actor?frame.AttackerX:frame.TargetX,0)+reactionOffset,1,1,1);
        }
        float p=(float)Visual003.Tick/e.Duration;int t=Visual003.Tick;var offset=Vector2.Zero;float scale=1,alpha=1,crop=1;
        if(e.Actor==actor)
        {
            if(e.Kind==BattleVisualKind003.SendOut)
            {
                scale=Math.Clamp((t-BattleEntranceTiming008.ThrowTicks)/(float)BattleEntranceTiming008.OpenTicks,0,1);
                alpha=scale>0?1:0;
            }
            if(e.Kind==BattleVisualKind003.WildEntrance)
                offset.X=SourceWaterIntro002.Applies(e.After)
                    ?-240+Math.Min(240,t*2)
                    :Mathf.Round(70*Math.Max(0,1-t/(float)BattleVisualPlayback003.EntranceSlideEnd101(e)));
            if(e.Kind==BattleVisualKind003.Recall && !e.WallyRecall002){scale=Math.Max(0,1-p);alpha=1-p;}
            if(e.Kind==BattleVisualKind003.Impact)offset.X=(t%4<2?-3:3);
            if(e.Kind==BattleVisualKind003.Move&&e.Move is{} move&&MoveVisualRules003.Family(move)=="Contact")
            {int reach=move==MoveId.QuickAttack?24:move==MoveId.Tackle?8:3;offset.X=(int)(MathF.Sin(p*MathF.PI)*reach)*(actor==0?1:-1);}
            if(e.Kind==BattleVisualKind003.Move&&e.Move==MoveId.FocusEnergy)offset.X=t%4<2?-1:1;
        }
        if(e.Kind==BattleVisualKind003.BounceStrike002&&e.Actor!=actor)
        {
            var center=BounceCenter002(e.Before,actor);
            offset.Y+=SourceBouncePresentation002.Strike(t,(int)center.Y).ShakeY;
        }
        if(e.Kind==BattleVisualKind003.Move&&e.Move==MoveId.Confusion&&e.Actor!=actor)offset=new((int)(Math.Sin(t*.7)*3),(int)(Math.Cos(t*.5)*2));
        offset += reactionOffset;
        return(offset,scale,alpha,crop);
    }
    private void DrawTransition003(BattleVisualSample003 sample)
    {
        var e=sample.Event!;int t=sample.Tick;
        if (sample.Transition == BattleTransition003.Wave)
        {
            DrawWaterWave002(t);
            return;
        }
        if (sample.Transition == BattleTransition003.Ripple)
        {
            DrawWaterRipple002(t);
            return;
        }
        if(t>=e.Duration-2)
        {
            DrawRect(new(0,0,240,160),Colors.Black);
            return;
        }
        if(WorldBefore003 is not null)DrawTextureRect(WorldBefore003,new(0,0,240,160),false);else DrawTexture(_background,Vector2.Zero);
        if(t<48)
        {
            int pulse=t%16;float grey=(pulse<8?pulse:16-pulse)/8f*.55f;
            DrawRect(new(0,0,240,160),new Color(.35f,.35f,.35f,grey));return;
        }
        int main=t-48;
        if(sample.Transition==BattleTransition003.Slice)
        {
            int fixedX=0,speed=256,accel=1;
            for(int i=0;i<=main;i++){fixedX+=speed;if(speed<=4095)speed+=accel;accel=Math.Min(128,accel*2);}
            int x=Math.Min(240,fixedX>>8);
            for(int row=0;row<20;row++){int left=row%2==0?0:240-x;DrawRect(new(left,row*8,x,8),Colors.Black);}
        }
        else if(sample.Transition==BattleTransition003.WhiteBars)
        {
            int[] delays=[0,20,15,40,10,25,35,5];
            for(int row=0;row<8;row++){int width=Math.Clamp((main-delays[row])*16,0,240);DrawRect(new(240-width,row*20,width,20),Colors.White);}
            if(main>34)DrawRect(new(0,0,240,160),new Color(0,0,0,Math.Clamp((main-34)/20f,0,1)));
        }
        else if(sample.Transition==BattleTransition003.PokeballsTrail)
        {
            int[] delays=[0,32,64,18,48];
            for(int row=0;row<5;row++)
            {
                int x=Math.Clamp((main-delays[row])*8,0,272);if(x==0)continue;
                bool right=row%2==1;int left=right?240-x:0;DrawRect(new(left,row*32,x,32),Colors.Black);
                Particle003("poke-ball",new(right?240-x:x,row*32+16),16,16,0,1,2);
            }
        }
        else
        {
            for(int row=0;row<20;row++){int width=Math.Clamp(main*12-row*5,0,280);DrawRect(new(0,row*8,width,8),Colors.Black);DrawRect(new(240-width,152-row*8,width,8),Colors.Black);}
        }
    }

    private void DrawWaterWave002(int tick)
    {
        var bounds = new Rect2(0, 0, SourceWaterWave002.Width, SourceWaterWave002.Height);
        var world = WorldBefore003 ?? _background;
        if (tick < SourceWaterWave002.IntroTicks)
        {
            var faded = _waterWavePalette002.Texture(world, SourceWaterWave002.GrayBlend(tick), SourceWaterWave002.IntroGray5);
            DrawTextureRect(faded, bounds, false);
            return;
        }
        int scanlineTick = tick - SourceWaterWave002.IntroTicks;
        if (scanlineTick >= SourceWaterWave002.ScanlineTicks)
        {
            DrawRect(bounds, Colors.Black);
            return;
        }
        DrawTextureRect(world, bounds, false);
        for (int y = 0; y < SourceWaterWave002.Height; y++)
        {
            int width = SourceWaterWave002.LeftBoundary(scanlineTick, y);
            if (width > 0) DrawRect(new(0, y, width, 1), Colors.Black);
        }
    }
    private void DrawBattleEffects003()
    {
        DrawTutorialTrainer002();
        DrawWildPlayerEntrance101();
        bool trainerDrawn=DrawTrainerIntroduction002();
        if(NativeSendOut002 is not null){DrawNativeSendOut002();return;}
        if(trainerDrawn)return;
        if(Visual003?.Event is not{} e)return;
        int t=Visual003.Tick;float p=(float)t/e.Duration;int actor=e.Actor;
        if (e.Kind is BattleVisualKind003.BideCharge or BattleVisualKind003.BideRelease)
        {
            if (e.Kind == BattleVisualKind003.BideRelease) DrawBideRelease(e, t);
            return;
        }
        if(DrawBounce002(e,t))return;
        if (DrawSurfAttack002(e, t)) return;
        if (e.WallyRecall002){DrawWallyRecall002();return;}
        if (WallySendOutFrame002 is { } sendOut){DrawWallySendOut002(sendOut);return;}
        Vector2 user=Anchor003(Math.Max(0,actor)),target=Anchor003(Math.Max(0,actor)^1);
        if((e.Kind is BattleVisualKind003.TrainerEntrance or BattleVisualKind003.TrainerExit || e.MessageTag008=="TrainerChallenge")
            &&SourceTrainerIntroduction002.For(Visual003.TrainerSymbol) is null)
        {
            if(e.Actor==0&&e.Before.CatchTutorial002)return;
            string? name=Visual003.TrainerSymbol switch{"TRAINER_RICK"=>"trainer-rick","TRAINER_ALLEN" or "TRAINER_CALVIN_1"=>"trainer-allen","TRAINER_TIANA"=>"trainer-tiana",{} symbol when symbol.Contains("BRENDAN")=>"player-brendan-front",{} symbol when symbol.Contains("MAY")=>"player-may-front",_=>null};
            float elapsed = e.RequiresConfirmation?0:t / (float)(e.Duration - 1);
            float offscreen = e.Kind == BattleVisualKind003.TrainerEntrance ? 1 - elapsed : elapsed;
            if(name is not null)DrawTexture(Effect003(name),new(Mathf.Round(151+97*offscreen),8));
            return;
        }
        if(e.Kind==BattleVisualKind003.SendOut)
        {
            Vector2 start=actor==0?new(24,68):new(208,24);Vector2 end=Anchor003(actor)+new Vector2(0,16);
            int opened=t-BattleEntranceTiming008.ThrowTicks;
            float arc=Math.Clamp(t/(float)BattleEntranceTiming008.ThrowTicks,0,1);
            Vector2 ball=start.Lerp(end,arc)+new Vector2(0,-30*MathF.Sin(arc*MathF.PI));
            if(opened<12)Particle003(opened>=5?"ball-open":"poke-ball",ball,16,16,opened is >=0 and <5?1:0);
            if(actor==0&&SourceTrainerIntroduction002.For(Visual003.TrainerSymbol) is not null)
            {
                if(SourceWallyPresentation002.SendingTrainerX(t) is {} center)
                {
                    var back=Effect003(Visual003.PlayerGender==0?"player-brendan-back":"player-may-back");
                    DrawTextureRectRegion(back,new(center-32,48,64,64),new(0,SourceWallyPresentation002.BackFrame(t)*64,64,64));
                }
            }
            else if(actor==0&&t<25){var back=Effect003(Visual003.PlayerGender==0?"player-brendan-back":"player-may-back");DrawTextureRectRegion(back,new(8,52,64,64),new(0,Math.Min(3,t/7)*64,64,64));}
            if(opened is >=0 and <20)for(int i=0;i<8;i++){float a=i*MathF.Tau/8;Vector2 point=end+new Vector2(MathF.Cos(a),MathF.Sin(a))*opened;DrawRect(new(point,new(2,2)),new Color(1,.75f,.85f,1-opened/20f));}
            return;
        }
        if(e.Kind==BattleVisualKind003.Recall){DrawCircle(Anchor003(actor),6+(1-p)*12,new Color(1,.4f,.6f,.25f));return;}
        if(e.NativeTackle104){DrawTackle104(e,Visual003!.Tick);return;}
        if (e.NativeGust110) { DrawGust110(e, Visual003!.Tick); return; }
        if (e.AnimatesPursuit)
        {
            var frame = PursuitPresentation.At(t, e.PursuitOnSwitch);
            if (frame.ImpactScale > 0)
                Particle003("impact", target + new Vector2(frame.TargetX, 0), 32, 32, scale: frame.ImpactScale);
            return;
        }
        if(e.Kind==BattleVisualKind003.Impact)
        {
            if(e.Move is MoveId.FocusEnergy or MoveId.Growl or MoveId.StringShot or MoveId.SandAttack)return;
            Particle003("impact",Anchor003(actor),32,32);return;
        }
        if(e.Kind==BattleVisualKind003.Recovery)
        {for(int i=0;i<4;i++)Particle003("heal-star",Anchor003(actor)+new Vector2((i-2)*9,-t/2),32,32,Math.Clamp(t/3,0,6));return;}
        if(e.Kind==BattleVisualKind003.Status)
        {for(int i=0;i<3;i++){float a=p*MathF.Tau+i*MathF.Tau/3;DrawCircle(Anchor003(actor)+new Vector2(MathF.Cos(a)*14,MathF.Sin(a)*5-15),2,new Color(.95f,.72f,.25f,.8f));}return;}
        if(e.Kind!=BattleVisualKind003.Move||e.Move is not{} move)return;
        string family=MoveVisualRules003.Family(move);
        if(family=="Drain")
        {
            for(int i=0;i<8;i++)
            {float q=Math.Clamp((t-i*4)/36f,0,1);if(t<i*4||q>=1)continue;Vector2 orb=target.Lerp(user,q)+new Vector2(0,MathF.Sin(q*MathF.Tau+i)*8);Particle003("orb",orb,16,16,2);}
        }
        else if(family=="Contact")
        {
            if(move==MoveId.Scratch&&t>4)Particle003("scratch",target,32,32,Math.Min(4,(t-4)/4));
            else if(move==MoveId.QuickAttack){for(int i=1;i<4;i++)DrawLine(user-new Vector2(i*7,0),user-new Vector2(i*7+9,0),new Color(1,1,1,.65f),1);}
        }
        else if(family is "WaterProjectile" or "FireProjectile")
        {
            for(int i=0;i<4;i++){float q=Math.Clamp((t-i*5)/(float)(e.Duration-18),0,1);if(t<i*5||q>=1)continue;Particle003(family=="WaterProjectile"?"water-bubble":"ember",user.Lerp(target,q)+new Vector2(0,MathF.Sin(q*MathF.PI)*-8),family=="WaterProjectile"?16:32,family=="WaterProjectile"?16:32,family=="WaterProjectile"?0:t/4%5);}
            if(e.Hit&&family=="WaterProjectile"&&p>.7f)Particle003("water-impact",target,32,32);
        }
        else if(family=="SoundRings")
        {for(int i=0;i<6;i++){float q=(t-i*2)/30f;if(q<0||q>1)continue;Particle003("ring",user.Lerp(target,q),16,32,0,1,1+q*.5f);}}
        else if(family=="ConfuseRay")
        {Vector2 point=p<.3f?user.Lerp(target,p/.3f):target+new Vector2(MathF.Sin(p*16)*18,MathF.Cos(p*16)*6-8);Particle003("confuse-ray",point,16,16);}
        else if(family=="Focus")
        {for(int i=0;i<5;i++){int age=(t-i*4+56)%24;Particle003("focus-energy",user+new Vector2((i-2)*7,16-age),16,32,Math.Min(3,age/6));}}
        else if(family=="Recovery")
        {
            bool targeted = SourceDirectMoveCatalog067.IsTargetedHpRecovery(move);
            if (targeted && !e.Hit) return;
            Vector2 recipient = targeted ? target : user;
            for(int i=0;i<4;i++){int age=t-i*7;if(age is <0 or >21)continue;Particle003("heal-star",recipient+new Vector2((i-2)*10,-age),32,32,Math.Clamp(age/3,0,6));}
        }
        else if(family=="Sound")
        {for(int i=0;i<3;i++)Particle003("noise-line",user+new Vector2((i+1)*14*(actor==0?1:-1),-i*4),32,32,t/4%4,.9f);}
        else if(family=="Sand")
        {for(int i=0;i<12;i++){float q=(t+i*3)%36/36f;Particle003("sand",user.Lerp(target,q)+new Vector2(0,((i*17)%19)-9),8,8);}}
        else if(family=="String")
        {for(int i=0;i<10;i++){float q=i/10f;if(q>p*1.5f)continue;Particle003("string-thread",user.Lerp(target,q)+new Vector2(0,MathF.Sin(q*20)*4),8,8);}}
        else if(family=="Psychic")
        {for(int i=0;i<4;i++)DrawArc(target,5+i*5,0,MathF.Tau,24,new Color(.8f,.4f,.8f,(1-p)*.5f),1);}
        else
        {
            // Deliberate visible fallback; never counted as source animation.
            Vector2 point=BattleSourceRules.Target(move) is "TARGET_USER" or "TARGET_USER_AND_ALLY"?user:target;
            for(int i=0;i<3;i++)DrawRect(new(point+new Vector2((i-1)*7,-t%18),new(2,2)),new Color(.9f,.85f,.45f,1-p));
        }
    }
}
