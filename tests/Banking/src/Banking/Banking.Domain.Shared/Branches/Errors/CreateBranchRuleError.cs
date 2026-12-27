using Moderato.Units.Primitives;

namespace Banking.Domain.Shared.Branches.Errors;

public union CreateBranchRuleError(InvalidUnitNameError, UnitArchivedError);
