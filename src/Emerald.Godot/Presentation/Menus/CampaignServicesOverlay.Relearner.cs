using Emerald.Application;
using Godot;

public partial class CampaignServicesOverlay
{
    private readonly Dictionary<string,Texture2D> _relearnerTextures=[];
    private Texture2D RelearnerTexture(string name)
    {
        if(!_relearnerTextures.TryGetValue(name,out var texture))
            _relearnerTextures[name]=texture=GD.Load<Texture2D>("res://RelearnerOriginal005/"+name+".png")
                ??throw new InvalidDataException("Missing source Move Relearner art: "+name);
        return texture;
    }
    private void RelearnerText(string text,int x,int y,int? fit=null)
        =>SourceText(text,x,y,fit is {} width?SummaryFitFont(text,width):"normal",standard:true);
    private bool DrawSourceRelearner(CampaignMenuView view)
    {
        if(view.Page!="Relearn"||view.Relearner is not {} model)return false;
        EnsureSummaryArt();
        DrawRect(new(0,0,240,160),Colors.Black);
        _source.Window(this,new(8,8,128,96),WindowFrame);
        _source.Window(this,new(152,8,80,96),WindowFrame);
        _source.Window(this,new(32,120,176,32),WindowFrame);
        int scroll=model.Scroll;
        for(int row=0;row<6&&scroll+row<=model.Moves.Count;row++)
        {
            int index=scroll+row;
            string name=index==model.Moves.Count?"CANCEL":model.Moves[index].Name;
            RelearnerText(name,160,9+row*16,68);
        }
        SourceCursor(152,9+(model.Selection-scroll)*16,true);
        string title=model.Contest?"CONTEST MOVES":"BATTLE MOVES";
        RelearnerText(title,8+(128-_source.Measure(title))/2,9);
        void RightLabel(string text,int right,int y)=>RelearnerText(text,right-_source.Measure(text),y);
        if(model.Contest)
        {RightLabel("APPEAL",100,33);RightLabel("JAM",100,49);}
        else
        {RelearnerText("PP/",12,49);RightLabel("POWER/",114,33);RightLabel("ACCURACY/",114,49);}
        if(model.Selection<model.Moves.Count)
        {
            var move=model.Moves[model.Selection];
            RelearnerText(model.Contest?move.ContestCategory:move.Type.ToString().ToUpperInvariant(),12,33);
            RelearnerText(model.Contest?move.ContestDescription:move.Description,8,73,128);
            if(model.Contest)
                for(int i=0;i<8;i++)
                {
                    DrawTexture(RelearnerTexture(i<move.Appeal?"appeal-full":"appeal-empty"),new(100+i%4*8,32+i/4*8));
                    DrawTexture(RelearnerTexture(i<move.Jam?"jam-full":"jam-empty"),new(100+i%4*8,48+i/4*8));
                }
            else
            {
                RelearnerText(move.MaxPp.ToString(),12+_source.Measure("PP/"),49);
                RelearnerText(move.Power<2?"---":move.Power.ToString(),114,33);
                RelearnerText(move.Accuracy==0?"---":move.Accuracy.ToString(),114,49);
                int category=move.Category switch{"Physical"=>0,"Special"=>1,_=>2};
                DrawTextureRectRegion(SummaryTexture("category_icons"),new(58,32,16,16),new(0,category*16,16,16));
            }
        }
        RelearnerText(model.Message,32,121,176);
        int bounce=_source.ScrollOffset(_sourceTicks);
        if(model.State=="List")
        {
            DrawTexture(_source.Texture("source-scroll-left"),new(23-bounce,12));
            DrawTexture(_source.Texture("source-scroll-right"),new(113+bounce,12));
            if(scroll>0)DrawTexture(_source.Texture("source-scroll-up"),new(188,4-bounce));
            if(scroll+6<model.Moves.Count+1)DrawTexture(_source.Texture("source-scroll-down"),new(188,100+bounce));
        }
        if(model.Yes is {} yes)
        {
            _source.Window(this,new(176,64,40,32),WindowFrame);
            RelearnerText("YES\nNO",184,65);SourceCursor(176,yes?65:81,true);
        }
        return true;
    }
}
