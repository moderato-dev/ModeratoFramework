using Microsoft.CodeAnalysis;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Minimal stand-in for the Moderato.Results package (same metadata names and members as ADR-0018), compiled into an
/// assembly named Moderato.Results. The analyzers recognise the types by name only.
/// </summary>
internal static class ResultsStandIn
{
    public const string Source = """
        namespace Moderato.Results;

        using System;

        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
        public sealed class MustUseAttribute : Attribute;

        public abstract record DomainError(string Code);

        public abstract record NotFoundError : DomainError { protected NotFoundError(string code) : base(code) { } }
        public abstract record InvalidReferenceError : DomainError { protected InvalidReferenceError(string code) : base(code) { } }
        public abstract record StateConflictError : DomainError { protected StateConflictError(string code) : base(code) { } }
        public abstract record RuleViolationError : DomainError { protected RuleViolationError(string code) : base(code) { } }
        public abstract record InvalidError : DomainError { protected InvalidError(string code) : base(code) { } }
        public abstract record ConcurrencyError : DomainError { protected ConcurrencyError(string code) : base(code) { } }

        public sealed record ConcurrencyConflictError() : ConcurrencyError("concurrency.conflict");

        public static class Result
        {
            public static Success Ok() => default;
            public static Success<T> Ok<T>(T value) where T : notnull => new(value);
            public static Failure<TError> Fail<TError>(TError error) where TError : notnull => new(error);
        }

        [MustUse] public readonly record struct Success;
        [MustUse] public readonly record struct Success<T>(T Value) where T : notnull;
        [MustUse] public readonly record struct Failure(DomainError Error);
        [MustUse] public readonly record struct Failure<TError>(TError Error) where TError : notnull;

        [MustUse]
        public readonly struct Result<T, TError> where T : notnull where TError : notnull
        {
            private readonly T _value;
            private readonly TError _error;
            private Result(T value, TError error, bool isSuccess) { _value = value; _error = error; IsSuccess = isSuccess; }
            public bool IsSuccess { get; }
            public bool IsFailure => !IsSuccess;
            public T Value => IsSuccess ? _value : throw new InvalidOperationException();
            public TError Error => IsFailure ? _error : throw new InvalidOperationException();
            public static implicit operator Result<T, TError>(T value) => new(value, default!, true);
            public Failure Failure => throw new NotSupportedException();
            public static implicit operator Result<T, TError>(DomainError error) => throw new NotSupportedException();
            public static implicit operator Result<T, TError>(Failure failure) => throw new NotSupportedException();
            public static implicit operator Result<T, TError>(TError error) => new(default!, error, false);
            public static implicit operator Result<T, TError>(Success<T> success) => new(success.Value, default!, true);
            public static implicit operator Result<T, TError>(Failure<TError> failure) => new(default!, failure.Error, false);
            public TResult Match<TResult>(Func<T, TResult> success, Func<TError, TResult> failure) =>
                IsSuccess ? success(_value) : failure(_error);
            public Result<TOther, TError> Map<TOther>(Func<T, TOther> map) where TOther : notnull =>
                IsSuccess ? map(_value) : _error;
        }

        [MustUse]
        public readonly struct Result<TError> where TError : notnull
        {
            private readonly TError _error;
            private Result(TError error, bool isSuccess) { _error = error; IsSuccess = isSuccess; }
            public bool IsSuccess { get; }
            public bool IsFailure => !IsSuccess;
            public TError Error => IsFailure ? _error : throw new InvalidOperationException();
            public Failure Failure => throw new NotSupportedException();
            public static implicit operator Result<TError>(DomainError error) => throw new NotSupportedException();
            public static implicit operator Result<TError>(Failure failure) => throw new NotSupportedException();
            public static implicit operator Result<TError>(TError error) => new(error, false);
            public static implicit operator Result<TError>(Success success) => new(default!, true);
            public static implicit operator Result<TError>(Failure<TError> failure) => new(failure.Error, false);
            public TResult Match<TResult>(Func<TResult> success, Func<TError, TResult> failure) =>
                IsSuccess ? success() : failure(_error);
        }
        """;

    private static readonly Lazy<Task<MetadataReference>> Compiled = new(
        () => Assemblies.CompileAsync("Moderato.Results", Source));

    public static Task<MetadataReference> ReferenceAsync() => Compiled.Value;
}
