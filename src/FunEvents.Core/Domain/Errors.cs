using FunEvents.Core.Common;

namespace FunEvents.Core.Domain;

/// <summary>Every business error in one place, so codes and messages stay consistent.</summary>
public static class Errors
{
    public static Error Required(string field) =>
        new(ErrorType.Validation, "validation.required", $"'{field}' is required.");

    public static Error InvalidQuantity(int max) =>
        new(ErrorType.Validation, "reservation.invalid_quantity", $"Quantity must be between 1 and {max}.");

    public static Error EventNotFound(string eventCode) =>
        new(ErrorType.NotFound, "event.not_found", $"Event '{eventCode}' does not exist.");

    public static Error UserNotFound(string userCode) =>
        new(ErrorType.NotFound, "user.not_found", $"User '{userCode}' does not exist.");

    public static Error ReservationNotFound(Guid id) =>
        new(ErrorType.NotFound, "reservation.not_found", $"Reservation '{id}' does not exist.");

    public static Error EventAlreadyStarted(string eventCode) =>
        new(ErrorType.Conflict, "event.already_started", $"Event '{eventCode}' has already started or finished.");

    public static Error SoldOut(string eventCode) =>
        new(ErrorType.Conflict, "event.sold_out", $"Event '{eventCode}' is sold out.");

    public static Error NotEnoughSeats(string eventCode, int available) =>
        new(ErrorType.Conflict, "event.not_enough_seats", $"Only {available} seat(s) left for event '{eventCode}'.");

    public static Error IdempotencyKeyReused(string key) =>
        new(ErrorType.Conflict, "reservation.idempotency_key_reused",
            $"Idempotency key '{key}' was already used for a different request.");

    public static Error HoldExpired(Guid id) =>
        new(ErrorType.Conflict, "reservation.expired", $"Reservation '{id}' has expired. Its seats were released.");

    public static Error InvalidStatus(Guid id, ReservationStatus status, string action) =>
        new(ErrorType.Conflict, "reservation.invalid_status", $"Reservation '{id}' is {status} and cannot be {action}.");

    public static Error ReservationChanged(Guid id) =>
        new(ErrorType.Conflict, "reservation.changed",
            $"Reservation '{id}' changed at the same time (it expired or was cancelled). Please check it again.");

    public static Error PaymentDeclined(string reason) =>
        new(ErrorType.PaymentDeclined, "payment.declined", $"Payment declined: {reason}");
}
