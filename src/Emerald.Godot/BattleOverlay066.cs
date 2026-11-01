using Godot;
using Emerald.Application;
using Emerald.Core;

/// <summary>Presentation only. Commands go through Application; stats, moves, damage and RNG remain in the existing domain.</summary>
public partial class BattleOverlay066:Control
{
    private CampaignBattleSnapshot? _snapshot;private SourceBitmapFont066 _font=null!;private Texture2D _frame=null!;
    private readonly Dictionary<SpeciesId,Texture2D> _front=[],_back=[];
    private static readonly SpeciesId[] Starters=[SpeciesId.Treecko,SpeciesId.Torchic,SpeciesId.Mudkip];
    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;_font=new();_frame=GD.Load<Texture2D>("res://Dialogue066/frame.png");
        foreach(var species in Starters.Concat([SpeciesId.Zigzagoon,SpeciesId.Poochyena,SpeciesId.Wurmple,SpeciesId.Taillow,SpeciesId.Shroomish])){string key=species.ToString().ToLowerInvariant();_front[species]=GD.Load<Texture2D>($"res://Battle066/{key}-front.png");_back[species]=GD.Load<Texture2D>($"res://Battle066/{key}-back.png");}
    }
    public void Present(CampaignBattleSnapshot? snapshot){_snapshot=snapshot;Visible=snapshot is not null;QueueRedraw();}
    private void Text(string text,int x,int y)=>_font.Draw(this,text,x,y);
    private void Cursor(int x,int y)=>DrawColoredPolygon([new Vector2(x,y+3),new Vector2(x+5,y+7),new Vector2(x,y+11)],new Color("383838"));
    public override void _Draw()
    {
        if(_snapshot is not {} s||_font is null)return;
        DrawRect(new(0,0,240,160),new Color("d8e8c0"));
        if(s.Phase is "SelectingStarter" or "ConfirmStarter")
        {
            Text("Choose a POKéMON!",16,12);
            for(int i=0;i<3;i++)
            {
                int x=8+i*78;DrawTextureRect(_front[Starters[i]],new(x+4,39,64,64),false);Text(Starters[i].ToString(),x+9,91);
                if(i==s.StarterSelection){DrawRect(new(x+1,37,75,72),new Color("607838"),false,1);Cursor(x+2,93);}
            }
            DrawTexture(_frame,new(0,112));
            if(s.Phase=="ConfirmStarter"){Text("Choose "+Starters[s.StarterSelection]+"?",16,121);Text(s.Yes?"YES     NO":"YES     NO",32,137);Cursor(s.Yes?22:70,137);}
            else Text("Left/Right: choose.  A: confirm.",12,121);
            return;
        }
        DrawEllipse(new(128,48,99,20),new Color("a8c890"));DrawEllipse(new(8,92,108,20),new Color("b0c890"));
        if(s.Opponent is {} opponent&&_front.TryGetValue(opponent,out var front))DrawTextureRect(front,new(145,8,64,64),false);
        if(s.Player is {} player&&_back.TryGetValue(player,out var back))DrawTextureRect(back,new(20,48,64,64),false);
        DrawRect(new(7,13,111,34),new Color("f8f0d8"));Text($"{s.Opponent} Lv{s.OpponentLevel}",11,14);Hp(s.OpponentHp,s.OpponentMaxHp,16,34,87);
        DrawRect(new(123,73,111,38),new Color("f8f0d8"));Text($"{s.Player} Lv{s.PlayerLevel}",127,74);Hp(s.PlayerHp,s.PlayerMaxHp,130,93,93);Text($"HP {s.PlayerHp}/{s.PlayerMaxHp}",144,96);
        DrawTexture(_frame,new(0,112));
        if(s.Choices is {} choices)
        {
            for(int i=0;i<choices.Count;i++){int x=24+i%2*110,y=121+i/2*16;Text(choices[i],x,y);if(s.ChoiceSelection==i)Cursor(x-9,y);}
        }
        else if(s.Phase=="Actions")
        {
            string[] labels=["FIGHT","BAG","POKéMON","RUN"];
            for(int i=0;i<4;i++){int x=24+i%2*110,y=121+i/2*16;Text(labels[i],x,y);if(s.ActionSelection==i)Cursor(x-9,y);}
        }
        else if(s.Phase=="Moves")
        {
            for(int i=0;i<s.Moves.Count;i++){var move=s.Moves[i];int x=16+i%2*113,y=121+i/2*16;Text($"{move.Name} {move.Pp}/{move.MaxPp}",x,y);if(s.MoveSelection==i)Cursor(x-8,y);}
        }
        else if(s.Phase=="Result")Text(s.Outcome switch{"Won"=>"You won!","OpponentFled"=>"Wild ZIGZAGOON fled!","Lost"=>"Your POKéMON fainted!",_=>s.Message},16,121);
        else Text(s.Message,12,121);
    }
    private void Hp(ushort hp,ushort max,int x,int y,int width)
    {DrawRect(new(x,y,width,4),new Color("505850"));int fill=max==0?0:(int)((uint)(width-2)*hp/max);DrawRect(new(x+1,y+1,fill,2),hp*2>max?new Color("58b870"):hp*5>max?new Color("e8c858"):new Color("e86858"));}
    private void DrawEllipse(Rect2 rect,Color color)
    {var points=Enumerable.Range(0,32).Select(i=>rect.GetCenter()+new Vector2(MathF.Cos(i*MathF.Tau/32)*rect.Size.X/2,MathF.Sin(i*MathF.Tau/32)*rect.Size.Y/2)).ToArray();DrawColoredPolygon(points,color);}
}
