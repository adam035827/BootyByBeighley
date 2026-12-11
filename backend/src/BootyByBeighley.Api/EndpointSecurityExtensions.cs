using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;

namespace BootyByBeighley.Api;

public static class EndpointSecurityExtensions
{
    public static TBuilder RequireAntiforgery<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.WithMetadata(new RequireAntiforgeryTokenAttribute());
        return builder;
    }

    public static RouteHandlerBuilder WithParameterValidation(this RouteHandlerBuilder builder)
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

            foreach (var argument in context.Arguments)
            {
                if (argument == null)
                    continue;

                var validationResults = new List<ValidationResult>();
                Validator.TryValidateObject(
                    argument,
                    new ValidationContext(argument),
                    validationResults,
                    validateAllProperties: true);

                foreach (var validationResult in validationResults)
                {
                    var memberNames = validationResult.MemberNames.Any()
                        ? validationResult.MemberNames
                        : [string.Empty];

                    foreach (var memberName in memberNames)
                    {
                        if (!errors.TryGetValue(memberName, out var messages))
                        {
                            errors[memberName] = [validationResult.ErrorMessage ?? "Invalid value."];
                            continue;
                        }

                        errors[memberName] = [.. messages, validationResult.ErrorMessage ?? "Invalid value."];
                    }
                }
            }

            return errors.Count > 0
                ? Results.ValidationProblem(errors)
                : await next(context);
        });
    }
}
