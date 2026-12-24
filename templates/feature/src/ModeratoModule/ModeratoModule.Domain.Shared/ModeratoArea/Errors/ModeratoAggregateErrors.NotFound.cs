using Moderato.Results;

namespace ModeratoModule.Domain.Shared.ModeratoArea.Errors;

public static partial class ModeratoAggregateErrors
{
    public sealed record NotFound(ModeratoAggregateId ModeratoAggregateId) : NotFoundError("moderato-area.not-found");
}
