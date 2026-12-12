using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;

namespace VinaExam.ArchitectureTests;

/// <summary>
/// Automated rate-limiting coverage guardrails: fails CI immediately if any controller action
/// lacks an explicit <see cref="EnableRateLimitingAttribute"/> (on the action or its controller)
/// or <see cref="DisableRateLimitingAttribute"/>, or references an unknown policy name.
/// </summary>
public sealed class RateLimitingArchitectureTests
{
    [Fact]
    public void RateLimitSettings_ShouldDefineAllTwelvePolicies()
    {
        RateLimitSettings.AllPolicyNames.Should().BeEquivalentTo(
        [
            "auth",
            "registration",
            "public-form",
            "api-default",
            "exam-autosave",
            "exam-start-submit",
            "heavy-export",
            "ai",
            "upload",
            "webhook",
            "live-monitor",
            "public-chat",
        ]);
    }

    [Fact]
    public void EveryControllerEndpoint_ShouldDeclareValidRateLimitPolicy_OrExplicitExemption()
    {
        var apiAssembly = typeof(Program).Assembly;
        var controllers = apiAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

        controllers.Should().HaveCountGreaterThanOrEqualTo(25);

        var missingPolicy = new List<string>();
        var unknownPolicy = new List<string>();
        var totalEndpoints = 0;

        foreach (var controller in controllers)
        {
            var classEnable = controller.GetCustomAttribute<EnableRateLimitingAttribute>();
            var classDisable = controller.GetCustomAttribute<DisableRateLimitingAttribute>();

            var actions = controller
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
                .ToList();

            foreach (var action in actions)
            {
                totalEndpoints++;
                var actionEnable = action.GetCustomAttribute<EnableRateLimitingAttribute>();
                var actionDisable = action.GetCustomAttribute<DisableRateLimitingAttribute>();

                if (actionDisable is not null || (actionEnable is null && classDisable is not null))
                {
                    continue;
                }

                var effectivePolicy = actionEnable?.PolicyName ?? classEnable?.PolicyName;
                if (string.IsNullOrWhiteSpace(effectivePolicy))
                {
                    missingPolicy.Add($"{controller.Name}.{action.Name}");
                    continue;
                }

                if (!RateLimitSettings.AllPolicyNames.Contains(effectivePolicy))
                {
                    unknownPolicy.Add($"{controller.Name}.{action.Name} -> '{effectivePolicy}'");
                }
            }
        }

        totalEndpoints.Should().BeGreaterThanOrEqualTo(154);
        missingPolicy.Should().BeEmpty(
            "every controller action must be covered by [EnableRateLimiting] (on the action or controller) or explicitly exempt via [DisableRateLimiting]");
        unknownPolicy.Should().BeEmpty(
            "every [EnableRateLimiting] attribute must reference one of the registered RateLimitSettings policies");
    }
}
