namespace Moderato.StronglyTypedValues;

/// <summary>
/// Creates Guids that SQL Server sorts in creation order. SQL Server compares a <c>uniqueidentifier</c> on its last 6
/// bytes first, then bytes 8-9, 6-7, 4-5 and 0-3, so an RFC 9562 version 7 Guid (timestamp in front) lands at a random
/// place in a clustered index. This puts the bytes of a version 7 Guid in that order: the millisecond timestamp in the
/// last 6 bytes, the random part in front. The result is not a version 7 Guid; it is ordered per millisecond and random
/// within one.
/// </summary>
public static class SqlServerSequentialGuid
{
    /// <summary>
    /// Byte positions (<see cref="Guid.ToByteArray()"/> layout) in the order SQL Server compares them.
    /// </summary>
    private static ReadOnlySpan<byte> SqlServerOrder => [10, 11, 12, 13, 14, 15, 8, 9, 6, 7, 4, 5, 0, 1, 2, 3];

    /// <summary>
    /// Creates a Guid for <paramref name="timestamp"/>, e.g. <c>SqlServerSequentialGuid.Create(time.GetUtcNow())</c>.
    /// </summary>
    /// <param name="timestamp">The creation time; its milliseconds since the Unix epoch are kept.</param>
    /// <returns>A Guid that SQL Server sorts after every Guid of an earlier millisecond.</returns>
    public static Guid Create(DateTimeOffset timestamp)
    {
        Span<byte> timeFirst = stackalloc byte[16];
        _ = Guid.CreateVersion7(timestamp).TryWriteBytes(timeFirst, bigEndian: true, out _);

        Span<byte> sqlServerOrdered = stackalloc byte[16];
        for (var rank = 0; rank < 16; rank++)
        {
            sqlServerOrdered[SqlServerOrder[rank]] = timeFirst[rank];
        }

        return new Guid(sqlServerOrdered);
    }
}
