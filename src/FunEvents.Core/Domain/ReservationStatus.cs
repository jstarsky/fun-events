namespace FunEvents.Core.Domain;

/// <summary>
/// The life of a reservation:
/// Held → Confirmed (paid), Held → Cancelled (by the buyer), Held → Expired (not paid in time).
/// Only a Held reservation can change.
/// </summary>
public enum ReservationStatus
{
    Held,
    Confirmed,
    Cancelled,
    Expired,
}
