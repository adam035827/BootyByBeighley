namespace BootyByBeighley.Application.Common.Exceptions;

public sealed class WorkoutNotFoundException(Guid workoutId)
    : Exception($"Workout {workoutId} was not found.");

public sealed class MovementNotFoundException(Guid movementId)
    : Exception($"Movement {movementId} was not found.");
