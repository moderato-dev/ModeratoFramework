using Banking.Application.Contracts.SafeDepositBoxes.Responses;
using Banking.Domain.Shared.Branches;
using Banking.Application.SafeDepositBoxes;
using Banking.Domain.SafeDepositBoxes;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Units.Abstractions;
using Moderato.Units.EntityFrameworkCore;
using Moderato.Units.Primitives;

namespace Banking.Infrastructure.Database.SafeDepositBoxes;

public sealed class BoxesInRegionReadStore(
    BankingDbContext db
) : IBoxesInRegionReadStore
{
    // <snippet:across-units>
    // The scope is in a region: its boxes, of the branches the user may see. The tenant filter stays.
    public Task<PagedResult<BoxListItem>> ListAsync(
        VisibleUnits visible,
        PageRequest page,
        CancellationToken cancellationToken) =>
        db.Set<SafeDepositBox>()
            .AcrossUnits(visible.Below<Region>())
            .OrderBy(box => box.Number).ThenBy(box => box.Id)
            .ToPagedResultAsync(
                page,
                box => new BoxListItem
                {
                    Id = box.Id,
                    Number = box.Number,
                    BranchId = EF.Property<UnitId>(box, UnitOwnership.KeyOf<Branch>()),
                },
                cancellationToken);
    // </snippet:across-units>
}
