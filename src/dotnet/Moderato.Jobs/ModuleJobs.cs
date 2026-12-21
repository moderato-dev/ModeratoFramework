namespace Moderato.Jobs;

/// <summary>The jobs and recurring declarations of one module; a singleton instance per <c>AddJobs</c>.</summary>
internal sealed record ModuleJobs(
    string ModuleName,
    IReadOnlyList<JobRegistration> Jobs,
    IReadOnlyList<RecurringDeclaration> Recurring);
