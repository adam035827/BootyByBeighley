using System.ComponentModel.DataAnnotations;

namespace BootyByBeighley.Api.Features;

public record AddWorkoutRequest(
    [Required][StringLength(255, MinimumLength = 1)] string Name,
    string? Description,
    [Range(1, 600)] int EstimatedDurationMinutes
);

public record AddMovementRequest(
    Guid MovementId,
    [Range(1, 20)] int PrescribedSets,
    [Range(1, 100)] int PrescribedReps,
    [Range(0, 300)] int? PrescribedRestSeconds
);

public record ReorderRequest([Range(-1, 1)] int Direction);
