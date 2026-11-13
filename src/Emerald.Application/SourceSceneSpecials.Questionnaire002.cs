using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private string? _questionnaireClerk002;

    internal void BindQuestionnaire002(NativeObjectRegistry objects)
    {
        if (state.CampaignServices005 is null ||
            !SourceQuestionnaireRules002.Clerks.TryGetValue(world.CurrentMap,out var clerk))
            throw new NotSupportedException("The questionnaire requires a represented source Mart and campaign owner.");
        var actor = objects.Find(clerk.Symbol);
        if (actor?.Definition.Map != world.CurrentMap || actor.Definition.GraphicsId != "OBJ_EVENT_GFX_MART_EMPLOYEE")
            throw new NotSupportedException("The source Mart employee is unavailable.");
        _questionnaireClerk002 = clerk.Symbol;
    }

    private int QuestionnaireClerk002()
    {
        if (_questionnaireClerk002 is null ||
            !SourceQuestionnaireRules002.Clerks.TryGetValue(world.CurrentMap,out var clerk) ||
            clerk.Symbol != _questionnaireClerk002)
            throw new InvalidOperationException("No validated questionnaire employee.");
        return clerk.Id;
    }

    public string? ResolveObjectResult(string special, int result) =>
        special == "GetMartEmployeeObjectEventId" && result == QuestionnaireClerk002()
            ? _questionnaireClerk002 : null;
}
