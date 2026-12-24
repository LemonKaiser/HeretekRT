using Robust.Shared.Configuration;

namespace Content.Shared._WH40K.Quests;

[CVarDefs]
public sealed class Wh40kQuestCVars
{
    public static readonly CVarDef<bool> UseRoute = CVarDef.Create("wh40k.quests.use_route", true, CVar.CLIENTONLY | CVar.ARCHIVE);
}
