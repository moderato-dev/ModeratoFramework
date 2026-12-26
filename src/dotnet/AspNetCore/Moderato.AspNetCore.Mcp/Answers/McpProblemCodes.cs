namespace Moderato.AspNetCore.Mcp;

// Keys of locales/*.json: what is wrong with an argument, and what to do per kind of error.
internal static class McpProblemCodes
{
    public const string ArgumentMissing = "mcp.argument-missing";
    public const string ArgumentUnknown = "mcp.argument-unknown";
    public const string ValueInvalid = "mcp.value-invalid";

    public const string AddArgument = "mcp.solution-add-argument";
    public const string UseKnownArguments = "mcp.solution-known-arguments";
    public const string FollowSchema = "mcp.solution-follow-schema";
    public const string CorrectValue = "mcp.solution-correct-value";
    public const string CorrectReference = "mcp.solution-correct-reference";
    public const string FindIt = "mcp.solution-find-it";
    public const string ReadState = "mcp.solution-read-state";
    public const string FollowRule = "mcp.solution-follow-rule";
    public const string ReadAgain = "mcp.solution-read-again";
}
