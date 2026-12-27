namespace MotorcycleRental.Api.OpenApi
{
    // What ErrorAnswer writes (ADR 0007), described for the document: nothing else uses these types.

    /// <summary>A refusal, as problem details (RFC 9457).</summary>
    public record Problem
    {
        /// <summary>The name of the status, for example "Conflict".</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>The status of the answer.</summary>
        public int Status { get; init; }

        /// <summary>What happened, in a sentence for a person. Absent when all that is wrong is in fields.</summary>
        public string? Detail { get; init; }

        /// <summary>Identifies this request, for whoever asks about its answer.</summary>
        public string TraceId { get; init; } = string.Empty;
    }

    /// <summary>The refusal of a request that could not be read or is not valid, with everything that is wrong in it.</summary>
    public record RequestProblem : Problem
    {
        /// <summary>What is wrong in each field: the name of the field, as the request spells it, and its messages. Absent when what is wrong is not about a field.</summary>
        public IDictionary<string, string[]>? Errors { get; init; }
    }
}
