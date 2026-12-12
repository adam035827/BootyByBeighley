namespace BootyByBeighley.Application.Common.Exceptions;

public sealed class PlanEnrollmentConflictException : InvalidOperationException
{
    public PlanEnrollmentConflictException(string message)
        : base(message)
    {
    }

    public PlanEnrollmentConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
