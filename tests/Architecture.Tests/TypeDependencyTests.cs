using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// <summary>Checks the dependencies of the compiled classes.</summary>
public class TypeDependencyTests
{
    public static TheoryData<string> Services => ["Observation", "Assessment", "Subscription", "Notification"];

    [Theory]
    [MemberData(nameof(Services))]
    public void Core_does_not_depend_on_frameworks_or_infrastructure(string service)
    {
        var result = Types.InAssembly(Assembly.Load($"{service}.Core"))
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.AspNetCore",
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "RabbitMQ",
                "SpaceWeather",
                $"{service}.Api")
            .GetResult();

        AssertNoViolations(result);
    }

    [Theory]
    [MemberData(nameof(Services))]
    public void Controllers_do_not_access_the_database(string service)
    {
        var result = Types.InAssembly(Assembly.Load($"{service}.Api"))
            .That()
            .Inherit(typeof(ControllerBase))
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Npgsql", $"{service}.Api.Persistence")
            .GetResult();

        AssertNoViolations(result);
    }

    private static void AssertNoViolations(NetArchTest.Rules.TestResult result) =>
        Assert.True(result.IsSuccessful, "Violations: " + string.Join(", ", result.FailingTypeNames ?? []));
}
