using Emerald.Application;
using Emerald.Battle;
using Godot;

public partial class BattleOverlay066
{
    public bool MoveInfoOpen013 {get;set;}
    public string? MoveInfoKey013 {get;set;}
    private Texture2D? _moveInfoHint013, _moveCategory013;

    private void DrawMoveInfo013(CampaignBattleSnapshot battle)
    {
        if(MoveInfoKey013 is not {} key || (uint)battle.MoveSelection>=(uint)battle.Moves.Count) return;
        if(!MoveInfoOpen013)
        {
            _moveInfoHint013??=GD.Load<Texture2D>("res://BetaFeedback013/move-info.png");
            DrawTexture(_moveInfoHint013,new(-2,76));
            // Keep the original MOVE INFO sprite. Only its GBA keycap is relabeled.
            // Erase only the native L ink, preserving the keycap's rounded outline.
            DrawRect(new(11,79,4,5),Colors.White);
            var label=BattleLayout001.Fit(key.ToUpperInvariant(),13,s=>_healthboxArt008.Measure(s,"small"));
            // Small font glyphs have four blank leading rows. Position their visible
            // seven-row ink inside the source keycap, rather than below it.
            int keyLeft=13-_healthboxArt008.Measure(label,"small")/2;
            _healthboxArt008.Text(this,label,keyLeft,74,"small",
                new Color("6b7373"),Colors.White,new Rect2(6,78,14,7));
            _geometry.Add(new{kind="moveInfoHint",key,label,keyLeft,keyTop=74,
                keycap=new{x=6,y=78,width=14,height=7}});
            return;
        }
        var move=MoveCatalog.Get(battle.Moves[battle.MoveSelection].Id);
        var description=CampaignSummaryMetadata005.Instance.Move((int)move.Id).Description;
        var lines=Wrap(description,142).ToArray();
        int top=Math.Max(1,Math.Min(50,111-28-12*lines.Length));
        _battleSelectionWindow008!.Draw(this,new(0,top,160,111-top),CaptureWindowFrame006);
        Text("CAT:",10,top+5,26);
        int category=move.Category switch{MoveCategory.Physical=>0,MoveCategory.Special=>1,_=>2};
        _moveCategory013??=GD.Load<Texture2D>("res://SummaryArt005/category_icons.png");
        DrawTextureRectRegion(_moveCategory013,new(36,top+4,16,16),new(0,category*16,16,16));
        Text("PWR: "+(move.Power<2?"--":move.Power.ToString()),57,top+5,48);
        Text("ACC: "+(move.Accuracy<2?"--":move.Accuracy.ToString()),107,top+5,47);
        for(int i=0;i<lines.Length;i++) Text(lines[i],9,top+19+12*i,142);
        _geometry.Add(new{kind="moveInfo",move.Id,move.Category,move.Power,move.Accuracy,description,key});
    }
}
