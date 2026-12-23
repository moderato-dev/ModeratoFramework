namespace Moderato.Jobs;

internal sealed record ModuleJobs(
    string ModuleName,
    IReadOnlyList<JobRegistration> Jobs,
    IReadOnlyList<RecurringDeclaration> Recurring);
