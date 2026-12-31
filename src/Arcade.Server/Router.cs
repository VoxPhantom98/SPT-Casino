using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Models.Utils;

namespace Casino.ExtraGames;

public record ArcadeRequest : IRequestData
{
    public string Action { get; set; } = "state";
    public string Game { get; set; } = "craps";
    public string Wallet { get; set; } = "Roubles";
    public long Stake { get; set; }
    public int Revision { get; set; }
    public bool Physical { get; set; }
    public int Die1 { get; set; }
    public int Die2 { get; set; }
    public string WheelDistributionId { get; set; } = "";
}
[Injectable]
public class ArcadeCallbacks(ArcadeService service, EventOutputHolder output, HttpResponseUtil http)
{
    public async ValueTask<string> Play(ArcadeRequest request, MongoId id)
        => http.NoBody(await service.Handle(request, id, output.GetOutput(id)));
}
[Injectable(TypePriority = OnLoadOrder.Routers)]
public class ArcadeRouter(JsonUtil json, ArcadeCallbacks callbacks) : StaticRouter(json,
    [new RouteAction<ArcadeRequest>("/casino/extra/play", async (url, body, id, output, ct) => await callbacks.Play(body, id))]);

[Injectable(TypePriority = OnLoadOrder.PostLoad + 30)]
public class ArcadeStartup(ArcadeService service) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken ct)
    {
        _ = service; // Resolve and validate the existing casino bank dependencies at startup.
        Console.WriteLine($"[Casino Extra Games] Craps and Fortune Wheel ready; wheel RTP {Casino.Arcade.FortuneWheel.ReturnToPlayer:P0}.");
        return Task.CompletedTask;
    }
}
