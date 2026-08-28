using Velopack;

namespace EasyDictate.App;

internal static class UpdateService
{
    private const string UpdateUrl = "https://reallycool.lol/updates";

    public static UpdateManager CreateManager() => new(UpdateUrl);

    public static void ApplyPendingUpdateBeforeStartup()
    {
        var manager = CreateManager();
        if (manager.IsInstalled && manager.UpdatePendingRestart is { } pendingUpdate)
        {
            manager.ApplyUpdatesAndRestart(pendingUpdate);
        }
    }
}
