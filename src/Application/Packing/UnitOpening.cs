using PharmaTrace.Application.Identity;
using PharmaTrace.Domain.Common;

namespace PharmaTrace.Application.Packing;

/// <param name="Problem">Null when the new carton or pallet can open.</param>
internal sealed record NewUnit(PackingStatus? Problem, Guid CompanyId = default, string Sscc = "");

/// <summary>What a new carton and a new pallet both need: an own location and the next SSCC code.</summary>
public sealed class UnitOpening(IPackingStore store, ICompanyDirectory companies, ICurrentUser currentUser)
{
    internal async Task<NewUnit> PrepareAsync(
        Guid locationId, char extensionDigit, CancellationToken cancellationToken)
    {
        var companyId = currentUser.CompanyId
            ?? throw new InvalidOperationException("Only a user of a factory can pack.");

        var location = await companies.FindLocationAsync(locationId, cancellationToken);
        if (location?.CompanyId != companyId)
        {
            return new(PackingStatus.NotOwnLocation);
        }

        return await companies.FindGs1PrefixAsync(companyId, cancellationToken) is { } prefix
            ? new(null, companyId,
                Sscc.Create(extensionDigit, prefix, await store.NextSsccNumberAsync(cancellationToken)))
            : new(PackingStatus.NoGs1Prefix);
    }
}
