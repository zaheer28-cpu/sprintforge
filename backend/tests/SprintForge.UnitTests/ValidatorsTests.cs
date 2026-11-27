using FluentAssertions;
using SprintForge.Application.DTOs;
using SprintForge.Application.Validators;

namespace SprintForge.UnitTests;

public class ValidatorsTests
{
    [Fact]
    public void RegisterValidator_ShouldFail_WhenPasswordWeak()
    {
        var validator = new RegisterRequestValidator();
        var result = validator.Validate(new RegisterRequest("user@test.dev", "weak", "Test User"));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Password");
    }

    [Fact]
    public void CreateProjectValidator_ShouldFail_WhenKeyContainsInvalidChars()
    {
        var validator = new CreateProjectRequestValidator();
        var result = validator.Validate(new CreateProjectRequest("Core", "123-BAD"));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Key");
    }

    [Fact]
    public void UpdateIssueStatusValidator_ShouldAccept_ValidKanbanStatuses()
    {
        var validator = new UpdateIssueStatusRequestValidator();
        foreach (var status in new[] { "Backlog", "Todo", "InProgress", "InReview", "Done" })
        {
            validator.Validate(new UpdateIssueStatusRequest(status)).IsValid.Should().BeTrue();
        }
        validator.Validate(new UpdateIssueStatusRequest("UnknownStatus")).IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateSprintValidator_ShouldFail_WhenEndBeforeStart()
    {
        var validator = new CreateSprintRequestValidator();
        var now = DateTime.UtcNow;
        var result = validator.Validate(new CreateSprintRequest("Sprint 1", "Goal", now, now.AddDays(-1)));
        result.IsValid.Should().BeFalse();
    }
}
