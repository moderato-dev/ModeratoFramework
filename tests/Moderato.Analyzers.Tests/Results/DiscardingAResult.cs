using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Results.DiscardedResultAnalyzer>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class DiscardingAResult
{
    private const string Repository = """
        public sealed record SaveError() : DomainError("save.failed");

        public interface IRepository
        {
            Result<SaveError> Save();
            Task<Result<SaveError>> SaveAsync();
            ValueTask<Result<SaveError>> SaveValueAsync();
            Result<int, SaveError> Load();
        }
        """;

    [Fact]
    public Task As_a_statement_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public void Handle() => {|MOD0101:repository.Save()|};
        }
        """);

    [Fact]
    public Task Of_an_awaited_task_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public async Task HandleAsync()
            {
                {|MOD0101:await repository.SaveAsync()|};
                {|MOD0101:await repository.SaveValueAsync()|};
            }
        }
        """);

    [Fact]
    public Task As_a_task_that_is_never_awaited_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public void Handle() => {|MOD0101:repository.SaveAsync()|};
        }
        """);

    [Fact]
    public Task With_a_discard_assignment_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public void Handle()
            {
                _ = {|MOD0101:repository.Load()|};
            }
        }
        """);

    [Fact]
    public Task In_a_local_that_is_never_read_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public async Task HandleAsync()
            {
                var {|MOD0101:saved|} = await repository.SaveAsync();
            }
        }
        """);

    [Fact]
    public Task Created_with_Result_Fail_and_a_forgotten_return_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler
        {
            public Result<SaveError> Handle(bool isBroken)
            {
                if (isBroken)
                    {|MOD0101:Result.Fail(new SaveError())|};
                {|MOD0101:Result.Ok()|};
                {|MOD0101:Result.Ok(5)|};
                return Result.Ok();
            }
        }
        """);

    [Fact]
    public Task From_a_lambda_whose_value_nobody_receives_is_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public void Handle(List<int> items) => items.ForEach(_ => {|MOD0101:repository.Save()|});
        }
        """);

    [Fact]
    public Task That_is_returned_checked_matched_or_passed_on_is_not_reported() => Verify.VerifyAsync(Repository + """
        public sealed class Handler(IRepository repository)
        {
            public Result<SaveError> Return() => repository.Save();

            public bool Check() => repository.Save().IsSuccess;

            public string Match() => repository.Save().Match(() => "ok", error => error.Code);

            public void PassOn() => Log(repository.Save());

            public Task<Result<SaveError>> Forward() => repository.SaveAsync();

            public int Assign()
            {
                Result<int, SaveError> loaded;
                loaded = repository.Load();
                return loaded.IsSuccess ? 1 : 0;
            }

            private static void Log(Result<SaveError> result) => Console.WriteLine(result.IsSuccess);
        }
        """);

    [Fact]
    public Task Of_a_type_without_MustUse_is_not_reported() => Verify.VerifyAsync("""
        public sealed class Handler
        {
            public bool TryIt() => true;
            public Task<int> CountAsync() => Task.FromResult(1);

            public async Task HandleAsync()
            {
                TryIt();
                _ = TryIt();
                await CountAsync();
                var unused = 5;
            }
        }
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);

    [Fact]
    public async Task Is_reported_in_test_projects_too_because_a_test_asserts_on_the_result()
    {
        var spec = await Verify.CreateAsync(Repository + """
            public sealed class OpeningAnAccount(IRepository repository)
            {
                public void Saves() => {|MOD0101:repository.Save()|};
            }
            """, "Banking.Domain.Tests");
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Is_not_reported_in_Moderato_Results_itself()
    {
        var spec = await Verify.CreateAsync(Repository + """
            public sealed class Internal(IRepository repository)
            {
                public void Saves() => repository.Save();
            }
            """, "Moderato.Results");
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }
}
