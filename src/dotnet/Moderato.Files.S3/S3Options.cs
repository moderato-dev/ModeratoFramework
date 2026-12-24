using Amazon.Runtime;

namespace Moderato.Files.S3;

/// <summary>Settings of the S3 adapter, section <see cref="SectionName"/>. Set <see cref="Region"/> for AWS or
/// <see cref="ServiceUrl"/> for another S3 storage.</summary>
public sealed class S3Options
{
    /// <summary>The configuration section; a named account is under <c>Accounts:&lt;name&gt;</c>.</summary>
    public const string SectionName = "Moderato:Files:S3";

    /// <summary>The AWS region (<c>eu-west-1</c>); with <see cref="ServiceUrl"/> the region to sign for.</summary>
    public string? Region { get; set; }

    /// <summary>The address of an S3 storage outside AWS (<c>http://localhost:9000</c>).</summary>
    public Uri? ServiceUrl { get; set; }

    /// <summary>Puts the bucket in the path instead of the host name; most storages outside AWS need it.</summary>
    public bool IsPathStyle { get; set; }

    /// <summary>The credentials; unset = the AWS default chain (IAM role, environment, profile). Code only.</summary>
    public AWSCredentials? Credentials { get; set; }
}
