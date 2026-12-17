using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay
{
    private void DrawLevelProgression()
    {
        if (Visual?.Event is not {} clip) return;
        if (clip.ReserveExperience is {} reserve && clip.Experience is {} stage)
        {
            _battleSelectionWindow??=new();
            _battleSelectionWindow.Draw(this,new(0,4,112,36),CaptureWindowFrame);
            Text(reserve,9,8,92);
            int pixels=BattleLayout.ExperienceFill(BattleExperiencePlayback.Sample(stage,Visual.Tick),64);
            for(int i=0;i<8;i++)
            {
                int fill=Math.Clamp(pixels-i*8,0,8);
                DrawTextureRectRegion(_expBar,new(12+i*8,24,8,8),new(fill*8,0,8,8));
            }
        }
        if (clip.DisplayLevel is not {} level) return;
        _battleSelectionWindow??=new();
        if(!level.Active)
        {
            _battleSelectionWindow.Draw(this,new(141,0,99,34),CaptureWindowFrame);
            string iconPath=SourceEvolutionResources.IconResource(level.Species);
            bool hasIcon=ResourceLoader.Exists(iconPath);
            if(hasIcon)DrawTextureRectRegion(GD.Load<Texture2D>(iconPath),new(144,1,32,32),new(0,0,32,32));
            Text(level.Name,hasIcon?174:150,8,hasIcon?57:81);
        }
        _battleSelectionWindow.Draw(this,new(143,55,97,105),CaptureWindowFrame);
        string[] labels=["MAX. HP","ATTACK","DEFENSE","SP. ATK","SP. DEF","SPEED"];
        static int[] Values(DerivedStats stats) => [stats.Hp,stats.Attack,stats.Defense,
            stats.SpecialAttack,stats.SpecialDefense,stats.Speed];
        var before=Values(level.Before);
        var after=Values(level.After);
        for(int i=0;i<labels.Length;i++)
        {
            int y=61+i*15;
            int gain=after[i]-before[i];
            string value=clip.StatTotals?after[i].ToString():(gain>=0?"+":"")+gain;
            Text(labels[i],151,y,60);
            Text(value,230-_font.Measure(value),y,30);
        }
        _geometry.Add(new{kind="levelStats",level.Species,level.Name,level.Level,level.Active,
            level.Before,level.After,Totals=clip.StatTotals});
    }
}
