namespace BootyByBeighley.Application.Common.Exceptions;

public sealed class WorkoutPlanNotFoundException(Guid planId)
    : Exception($"Workout plan {planId} was not found.");
