using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.WorkoutLogs;

namespace BootyByBeighley.Application.Features.WorkoutLogging.Commands;

public record SubmitWorkoutFeedbackCommand(
    Guid StudentId,
    Guid WorkoutLogEntryId,
    [Range(1, 5)] int DifficultyRating,
    [StringLength(500)] string? Comment
) : ICommand<WorkoutFeedbackDto>;

public sealed class SubmitWorkoutFeedbackCommandHandler(
    IWorkoutLogRepository logRepository)
    : ICommandHandler<SubmitWorkoutFeedbackCommand, WorkoutFeedbackDto>
{
    public async Task<WorkoutFeedbackDto> ExecuteAsync(
        SubmitWorkoutFeedbackCommand command, CancellationToken ct)
    {
        var logEntry = await logRepository.GetByIdAsync(command.WorkoutLogEntryId, ct)
            ?? throw new InvalidOperationException("Workout log entry was not found.");
        if (logEntry.UserId != command.StudentId)
            throw new InvalidOperationException("The workout log entry does not belong to this student.");
        if (logEntry.Status != WorkoutStatus.Completed)
            throw new InvalidOperationException("Feedback can only be submitted for a completed workout.");

        var feedback = WorkoutFeedback.Create(
            command.WorkoutLogEntryId,
            command.StudentId,
            command.DifficultyRating,
            command.Comment);

        var saved = await logRepository.SaveFeedbackAsync(feedback, ct);
        return new WorkoutFeedbackDto(saved.Id, saved.DifficultyRating);
    }
}

public record WorkoutFeedbackDto(Guid Id, int DifficultyRating);
