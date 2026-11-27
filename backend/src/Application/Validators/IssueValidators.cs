using FluentValidation;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Validators;

public class CreateIssueRequestValidator : AbstractValidator<CreateIssueRequest>
{
    public CreateIssueRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(10000);

        RuleFor(x => x.Status)
            .Must(s => string.IsNullOrWhiteSpace(s) || Enum.TryParse<IssueStatus>(s, true, out _))
            .WithMessage("Invalid issue status.");

        RuleFor(x => x.Priority)
            .Must(p => string.IsNullOrWhiteSpace(p) || Enum.TryParse<IssuePriority>(p, true, out _))
            .WithMessage("Invalid issue priority.");

        RuleFor(x => x.Type)
            .Must(t => string.IsNullOrWhiteSpace(t) || Enum.TryParse<IssueType>(t, true, out _))
            .WithMessage("Invalid issue type.");

        RuleFor(x => x.StoryPoints)
            .InclusiveBetween(0, 100)
            .When(x => x.StoryPoints.HasValue);
    }
}

public class UpdateIssueRequestValidator : AbstractValidator<UpdateIssueRequest>
{
    public UpdateIssueRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(10000);
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(s => Enum.TryParse<IssueStatus>(s, true, out _))
            .WithMessage("Invalid issue status.");
        RuleFor(x => x.Priority)
            .NotEmpty()
            .Must(p => Enum.TryParse<IssuePriority>(p, true, out _))
            .WithMessage("Invalid issue priority.");
        RuleFor(x => x.Type)
            .NotEmpty()
            .Must(t => Enum.TryParse<IssueType>(t, true, out _))
            .WithMessage("Invalid issue type.");
        RuleFor(x => x.StoryPoints)
            .InclusiveBetween(0, 100)
            .When(x => x.StoryPoints.HasValue);
    }
}

public class UpdateIssueStatusRequestValidator : AbstractValidator<UpdateIssueStatusRequest>
{
    public UpdateIssueStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(s => Enum.TryParse<IssueStatus>(s, true, out _))
            .WithMessage("Status must be Backlog, Todo, InProgress, InReview, or Done.");
    }
}

public class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentRequestValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MaximumLength(5000);
    }
}
