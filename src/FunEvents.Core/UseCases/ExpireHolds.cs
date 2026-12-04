using FunEvents.Core.Ports;

namespace FunEvents.Core.UseCases;

/// <summary>Releases the seats of holds that were not paid in time. A background job runs it.</summary>
public sealed class ExpireHolds(IReservationRepository reservations, TimeProvider clock)
{
    private const int BatchSize = 100;

    /// <returns>How many holds were expired.</returns>
    public async Task<int> ExecuteAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var expiredHolds = await reservations.GetExpiredHoldsAsync(now, BatchSize, ct);

        var released = 0;
        foreach (var hold in expiredHolds)
        {
            hold.MarkExpired(now);

            // False when the buyer confirmed or cancelled at the same moment: then nothing to do.
            if (await reservations.TryReleaseAsync(hold, ct))
            {
                released++;
            }
        }

        return released;
    }
}
