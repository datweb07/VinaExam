using FluentValidation;
using FluentValidation.Results;
using MediatR;
using NSubstitute;
using VinaExam.Application.Common.Behaviors;

namespace VinaExam.UnitTests.Application.Behaviors;

public sealed class ValidationBehaviorTests
{
    public sealed record CreateThingCommand(string Name) : IRequest<string>;

    private sealed class CreateThingValidator : AbstractValidator<CreateThingCommand>
    {
        public CreateThingValidator() => RuleFor(x => x.Name).NotEmpty();
    }

    private readonly RequestHandlerDelegate<string> _next = Substitute.For<RequestHandlerDelegate<string>>();

    public ValidationBehaviorTests() => _next.Invoke().Returns("handled");

    [Fact]
    public async Task Handle_NoValidators_CallsNext()
    {
        var behavior = new ValidationBehavior<CreateThingCommand, string>([]);

        var result = await behavior.Handle(new CreateThingCommand(""), _next, CancellationToken.None);

        result.Should().Be("handled");
        await _next.Received(1).Invoke();
    }

    [Fact]
    public async Task Handle_ValidRequest_CallsNext()
    {
        var behavior = new ValidationBehavior<CreateThingCommand, string>([new CreateThingValidator()]);

        var result = await behavior.Handle(new CreateThingCommand("ok"), _next, CancellationToken.None);

        result.Should().Be("handled");
    }

    [Fact]
    public async Task Handle_InvalidRequest_ThrowsValidationException_AndSkipsHandler()
    {
        var behavior = new ValidationBehavior<CreateThingCommand, string>([new CreateThingValidator()]);

        var act = () => behavior.Handle(new CreateThingCommand(""), _next, CancellationToken.None);

        var exception = await act.Should().ThrowAsync<ValidationException>();
        exception.Which.Errors.Should().ContainSingle(e => e.PropertyName == nameof(CreateThingCommand.Name));
        await _next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Handle_MultipleValidators_AggregatesAllFailures()
    {
        var second = Substitute.For<IValidator<CreateThingCommand>>();
        second.ValidateAsync(Arg.Any<IValidationContext>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult([new ValidationFailure("Other", "Other is wrong")]));
        var behavior = new ValidationBehavior<CreateThingCommand, string>([new CreateThingValidator(), second]);

        var act = () => behavior.Handle(new CreateThingCommand(""), _next, CancellationToken.None);

        (await act.Should().ThrowAsync<ValidationException>())
            .Which.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo("Name", "Other");
    }
}
