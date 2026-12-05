using System.Reflection;
using MediatR;
using NetArchTest.Rules;

namespace VinaExam.ArchitectureTests;

/// <summary>
/// Enforces the Clean Architecture dependency rule: dependencies point inwards only
/// (Api -> Infrastructure -> Application -> Domain). A violation fails the build in CI.
/// </summary>
public sealed class LayerDependencyTests
{
    private const string DomainNamespace = "VinaExam.Domain";
    private const string ApplicationNamespace = "VinaExam.Application";
    private const string InfrastructureNamespace = "VinaExam.Infrastructure";
    private const string ApiNamespace = "VinaExam.Api";

    private static readonly Assembly DomainAssembly = typeof(VinaExam.Domain.Common.Entity).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(VinaExam.Application.DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(VinaExam.Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void Domain_ShouldNotDependOn_AnyOtherLayerOrFramework()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                ApplicationNamespace,
                InfrastructureNamespace,
                ApiNamespace,
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "MediatR")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(FailingTypes(result));
    }

    [Fact]
    public void Application_ShouldNotDependOn_InfrastructureOrApi()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, ApiNamespace, "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(FailingTypes(result));
    }

    [Fact]
    public void Infrastructure_ShouldNotDependOn_Api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(FailingTypes(result));
    }

    [Fact]
    public void Handlers_ShouldBeInternalAndSealed()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .ImplementInterface(typeof(IRequestHandler<,>))
            .Should()
            .NotBePublic()
            .And()
            .BeSealed()
            .GetResult();

        result.IsSuccessful.Should().BeTrue(FailingTypes(result));
    }

    [Fact]
    public void Domain_Namespace_IsCorrect() =>
        DomainAssembly.GetName().Name.Should().Be(DomainNamespace);

    private static string FailingTypes(TestResult result) =>
        "these types break the rule: " + string.Join(", ", result.FailingTypeNames ?? []);
}
