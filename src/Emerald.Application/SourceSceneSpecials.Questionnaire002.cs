using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private string? _questionnaireClerk;

    internal void BindQuestionnaire(NativeObjectRegistry objects)
    {
        if (state.CampaignServices is null ||
            !QuestionnaireRules.Clerks.TryGetValue(world.CurrentMap,out var clerk))
            throw new NotSupportedException("The questionnaire requires a represented source Mart and campaign owner.");
        var actor = objects.Find(clerk.Symbol);
        if (actor?.Definition.Map != world.CurrentMap || actor.Definition.GraphicsId != "OBJ_EVENT_GFX_MART_EMPLOYEE")
            throw new NotSupportedException("The source Mart employee is unavailable.");
        _questionnaireClerk = clerk.Symbol;
    }

    private int QuestionnaireClerk()
    {
        if (_questionnaireClerk is null ||
            !QuestionnaireRules.Clerks.TryGetValue(world.CurrentMap,out var clerk) ||
            clerk.Symbol != _questionnaireClerk)
            throw new InvalidOperationException("No validated questionnaire employee.");
        return clerk.Id;
    }

    public string? ResolveObjectResult(string special, int result) =>
        special == "GetMartEmployeeObjectEventId" && result == QuestionnaireClerk()
            ? _questionnaireClerk : null;
}
