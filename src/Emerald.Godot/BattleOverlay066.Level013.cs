using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay066
{
    private void DrawLevelProgression013()
    {
        if (Visual003?.Event is not {} clip) return;
        if (clip.ReserveExperience013 is {} reserve && clip.Experience008 is {} stage)
        {
            _battleSelectionWindow008??=new();
            _battleSelectionWindow008.Draw(this,new(0,4,112,36),CaptureWindowFrame006);
            Text(reserve,9,8,92);
            int pixels=BattleLayout001.ExperienceFill(BattleExperiencePlayback008.Sample(stage,Visual003.Tick),64);
            for(int i=0;i<8;i++)
            {
                int fill=Math.Clamp(pixels-i*8,0,8);
                DrawTextureRectRegion(_expBar008,new(12+i*8,24,8,8),new(fill*8,0,8,8));
            }
        }
        if (clip.Level013 is not {} level) return;
        _battleSelectionWindow008??=new();
        if(!level.Active)
        {
            _battleSelectionWindow008.Draw(this,new(141,0,99,34),CaptureWindowFrame006);
            string iconPath="res://NicknameOriginal005/icon-"+(int)level.Species+".png";
            bool hasIcon=ResourceLoader.Exists(iconPath);
            if(hasIcon)DrawTextureRectRegion(GD.Load<Texture2D>(iconPath),new(144,1,32,32),new(0,0,32,32));
            Text(level.Name,hasIcon?174:150,8,hasIcon?57:81);
        }
        _battleSelectionWindow008.Draw(this,new(143,55,97,105),CaptureWindowFrame006);
        string[] labels=["MAX. HP","ATTACK","DEFENSE","SP. ATK","SP. DEF","SPEED"];
        static int[] Values(DerivedStats stats) => [stats.Hp,stats.Attack,stats.Defense,
            stats.SpecialAttack,stats.SpecialDefense,stats.Speed];
        var before=Values(level.Before);
        var after=Values(level.After);
        for(int i=0;i<labels.Length;i++)
        {
            int y=61+i*15;
            int gain=after[i]-before[i];
            string value=clip.StatTotals013?after[i].ToString():(gain>=0?"+":"")+gain;
            Text(labels[i],151,y,60);
            Text(value,230-_font.Measure(value),y,30);
        }
        _geometry.Add(new{kind="levelStats",level.Species,level.Name,level.Level,level.Active,
            level.Before,level.After,Totals=clip.StatTotals013});
    }
}
