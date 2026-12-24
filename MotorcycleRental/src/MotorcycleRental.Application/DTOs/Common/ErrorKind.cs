namespace MotorcycleRental.Application.DTOs.Common
{
    /// <summary>Why a result is not a success. It is set where the result is created and never read from its text.</summary>
    public enum ErrorKind
    {
        /// <summary>No error.</summary>
        None,

        /// <summary>The request itself is not valid.</summary>
        Validation,

        /// <summary>What was asked for does not exist.</summary>
        NotFound,

        /// <summary>A rule, a limit or a conflict said no.</summary>
        Refusal,

        /// <summary>The system could not do it.</summary>
        Failure
    }
}
