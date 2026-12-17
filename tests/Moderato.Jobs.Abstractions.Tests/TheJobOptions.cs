namespace Moderato.Jobs.Abstractions.Tests;

public sealed class TheJobOptions
{
    [Fact]
    public void Default_has_no_deduplication_key() =>
        Assert.Null(JobOptions.Default.DeduplicationKey);

    [Fact]
    public void Deduplicate_sets_the_key() =>
        Assert.Equal("hold-42", JobOptions.Deduplicate("hold-42").DeduplicationKey);

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Rejects_an_empty_deduplication_key(string key) =>
        Assert.Throws<ArgumentException>(() => JobOptions.Deduplicate(key));

    [Fact]
    public void Rejects_a_deduplication_key_longer_than_two_hundred_characters() =>
        Assert.Throws<ArgumentException>(() => JobOptions.Deduplicate(new string('k', 201)));
}
