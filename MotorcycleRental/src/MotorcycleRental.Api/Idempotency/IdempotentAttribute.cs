namespace MotorcycleRental.Api.Idempotency
{
    /// <summary>
    /// Marks an endpoint that is applied once for each value of the header Idempotency-Key: a repeated request gets the
    /// answer of the first one (ADR 0009). The mark is all an endpoint needs; its document describes the header too.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class IdempotentAttribute : Attribute;
}
