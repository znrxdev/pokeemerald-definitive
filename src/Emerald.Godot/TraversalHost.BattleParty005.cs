using Emerald.Application;

public partial class TraversalHost
{
    private void PlayBattlePartyCue005(string owner,CampaignMenuView001? before,CampaignMenuView001? after)
    {
        if(before is null&&after is null)return;
        bool changed=before?.Page!=after?.Page||before?.PartySelection!=after?.PartySelection||
            before?.Selection!=after?.Selection||before?.Summary?.Page!=after?.Summary?.Page||
            before?.Summary?.SelectedMove!=after?.Summary?.SelectedMove;
        if(changed)_session.Events?.Sounds?.Play(owner,after?.Page=="PartyNotice"?"SE_FAILURE":"SE_SELECT");
    }
}
