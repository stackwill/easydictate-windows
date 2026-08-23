using Velopack;
using Velopack.Sources;

namespace EasyDictate.App;

internal static class UpdateService
{
    private const string RepositoryUrl = "https://github.com/stackwill/easydictate-windows";

    public static UpdateManager CreateManager() =>
        new(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));

    public static void ApplyPendingUpdateBeforeStartup()
    {
        var manager = CreateManager();
        if (manager.IsInstalled && manager.UpdatePendingRestart is { } pendingUpdate)
        {
            manager.ApplyUpdatesAndRestart(pendingUpdate);
        }
    }
}
