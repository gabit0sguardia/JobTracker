using FluentValidation;
using JobTracker.Application.Features.Import;
using JobTracker.Application.Features.JobOffers;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace JobTracker.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        services.AddMediator(assembly);

        services.AddScoped<IngestService>();
        services.AddScoped<ImportService>();

        services.AddValidatorsFromAssembly(assembly);
        return services;
    }
}

// ---------------- Validators ----------------

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(1).MaximumLength(128);
    }
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(10).MaximumLength(128)
            .Matches("[A-Z]").WithMessage("La nueva contraseña debe incluir una mayúscula.")
            .Matches("[a-z]").WithMessage("La nueva contraseña debe incluir una minúscula.")
            .Matches(@"\d").WithMessage("La nueva contraseña debe incluir un número.")
            .NotEqual(x => x.CurrentPassword).WithMessage("La nueva contraseña debe ser distinta de la actual.");
    }
}

public class JobOfferSubmissionValidator : AbstractValidator<JobOfferSubmissionDto>
{
    public JobOfferSubmissionValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Company).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Portal).NotEmpty().MaximumLength(100);
        RuleFor(x => x.OriginalUrl).NotEmpty().Must(BeAbsoluteHttpUrl).WithMessage("originalUrl debe ser una URL http/https absoluta.");
        RuleFor(x => x.ApplicationUrl).Must(BeAbsoluteHttpUrl).When(x => !string.IsNullOrEmpty(x.ApplicationUrl))
            .WithMessage("applicationUrl debe ser una URL http/https absoluta.");
        RuleFor(x => x.Description).MaximumLength(20000);
        RuleFor(x => x.Requirements).MaximumLength(20000);
        RuleFor(x => x.CompatibilityScore).InclusiveBetween(0, 100).When(x => x.CompatibilityScore.HasValue);
        RuleFor(x => x.Seniority).Must(BeEnumValue<Seniority>).When(x => !string.IsNullOrEmpty(x.Seniority))
            .WithMessage("seniority no es un valor aceptado.");
        RuleFor(x => x.WorkMode).Must(BeEnumValue<WorkMode>).When(x => !string.IsNullOrEmpty(x.WorkMode))
            .WithMessage("workMode no es un valor aceptado.");
        RuleFor(x => x.EmploymentType).Must(BeEnumValue<EmploymentType>).When(x => !string.IsNullOrEmpty(x.EmploymentType))
            .WithMessage("employmentType no es un valor aceptado.");
        RuleFor(x => x.VerificationStatus).Must(BeEnumValue<VerificationStatus>).When(x => !string.IsNullOrEmpty(x.VerificationStatus))
            .WithMessage("verificationStatus no es un valor aceptado.");
        RuleFor(x => x.PublicationDatePrecision).Must(BeEnumValue<PublicationDatePrecision>).When(x => !string.IsNullOrEmpty(x.PublicationDatePrecision))
            .WithMessage("publicationDatePrecision no es un valor aceptado.");
        RuleFor(x => x.Technologies).Must(t => t.Count <= 50).WithMessage("Máximo 50 tecnologías por oferta.");
    }

    private static bool BeAbsoluteHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static bool BeEnumValue<TEnum>(string? value) where TEnum : struct, Enum =>
        string.IsNullOrEmpty(value) || Enum.TryParse<TEnum>(value, ignoreCase: true, out _);
}

public class BatchRequestValidator : AbstractValidator<BatchRequestDto>
{
    public BatchRequestValidator()
    {
        RuleFor(x => x.ExecutionStatus).Must(BeExecutionStatus).When(x => !string.IsNullOrEmpty(x.ExecutionStatus))
            .WithMessage("executionStatus no es un valor aceptado.");
        RuleFor(x => x.Offers).NotNull();
        RuleFor(x => x.Offers.Count).LessThanOrEqualTo(IngestService.MaxOffersPerBatch)
            .WithMessage($"Máximo {IngestService.MaxOffersPerBatch} ofertas por lote.");
        // Per-item validation happens in IngestService so partially valid batches are processed
        // (invalid items are rejected individually; valid ones are persisted).
    }

    private static bool BeExecutionStatus(string? value) =>
        string.IsNullOrEmpty(value) || Enum.TryParse<SearchExecutionStatus>(value, true, out _);
}

public class CreateAgentDtoValidator : AbstractValidator<CreateAgentDto>
{
    public CreateAgentDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Provider).MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Color).Matches(@"^#[0-9a-fA-F]{6}$").When(x => !string.IsNullOrEmpty(x.Color))
            .WithMessage("El color debe ser un hexadecimal #RRGGBB.");
    }
}

public class CreateApiKeyDtoValidator : AbstractValidator<CreateApiKeyDto>
{
    public CreateApiKeyDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Permissions).NotNull().Must(p => p.All(IsValidPermission))
            .WithMessage("Permiso no reconocido.");
        RuleFor(x => x.ExpiresAt).Must(d => d is null || d > DateTime.UtcNow)
            .WithMessage("La fecha de vencimiento debe ser futura.");
    }

    private static bool IsValidPermission(string p) => Enum.TryParse<ApiKeyPermission>(p, true, out _);
}

public class CreateApplicationDtoValidator : AbstractValidator<CreateApplicationDto>
{
    public CreateApplicationDtoValidator()
    {
        RuleFor(x => x.JobOfferId).NotEmpty();
    }
}

public class CreateReminderDtoValidator : AbstractValidator<CreateReminderDto>
{
    public CreateReminderDtoValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.DueAt).NotEmpty();
    }
}
