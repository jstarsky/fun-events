using System.Diagnostics.CodeAnalysis;

namespace FunEvents.Core.Common;

/// <summary>What kind of problem it is. The HTTP adapter turns each kind into a status code.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    PaymentDeclined,
}

/// <summary>A business error: a stable code for machines and a message for people.</summary>
public sealed record Error(ErrorType Type, string Code, string Message);

/// <summary>
/// The outcome of a use case: either a value or an error.
/// Expected business failures (sold out, not found…) are returned, not thrown.
/// </summary>
public sealed class Result<T>
{
    private Result(T? value, Error? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public Error? Error { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static implicit operator Result<T>(T value) => new(value, null);

    public static implicit operator Result<T>(Error error) => new(default, error);
}
