using MudPlay.Services;
using MudPlay.Services.Patterns;

namespace MudPlay.Game.Map;

// A roost keeper's refusal ends the flight wait at once (GAME_MECHANICS "Gryphon roost
// flights"). "Never stood on that roost" is the game saying the mark isn't held, so that
// mark is kept as missing and no later walk plans the flight. A boat or flight step's
// party relay or keeper ask turned away for talking too fast is sent again.
public sealed class RoostRefusals
{
    public RoostRefusals(MessageRouter router, AutoWalkManager walker, RoostMarks? marks)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(walker);
        router.Subscribe(KnownPatterns.RoostNeverStood, _ =>
        {
            if (walker.KeeperRefusedFlight("never stood on that roost")?.Requires is { } mark)
                marks?.Record(new Dictionary<int, int> { [mark.Ability] = 0 }, "the keeper's refusal");
        });
        router.Subscribe(KnownPatterns.RoostFareShort, _ => walker.KeeperRefusedFlight("the fare isn't carried"));
        // A relay or keeper ask turned away for talking too fast was never heard: send it again.
        router.Subscribe(KnownPatterns.TalkTooFast, _ => walker.TalkThrottled());
    }
}
