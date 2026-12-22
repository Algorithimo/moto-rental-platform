using System.Reflection;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Infrastructure.Data;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Assembly = System.Reflection.Assembly;

namespace MotorcycleRental.UnitTests.Architecture;

/// <summary>
/// The principles of docs/adr/0005-architecture-principles.md, one test each. A test here fails when a change
/// makes a module depend on something it must not know.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Rental).Assembly;
    private static readonly Assembly Application = typeof(RentalService).Assembly;
    private static readonly Assembly Infrastructure = typeof(AppDbContext).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    private static readonly ArchUnitNET.Domain.Architecture Code =
        new ArchLoader().LoadAssemblies(Domain, Application, Infrastructure, Api).Build();

    private static string[] References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).Order().ToArray();

    [Fact]
    public void The_domain_depends_on_nothing_but_the_base_library()
    {
        // "netstandard" is a facade of the base library; the coverage tool adds it when it instruments the assembly.
        Assert.All(References(Domain), name => Assert.True(name.StartsWith("System.") || name is "netstandard" or "mscorlib", name));
    }

    [Fact]
    public void The_application_depends_on_the_domain_and_on_no_technology_of_the_outside()
    {
        string[] forbidden = ["MotorcycleRental.Infrastructure", "MotorcycleRental.Api", "Microsoft.EntityFrameworkCore", "Npgsql", "RabbitMQ", "Microsoft.AspNetCore", "Serilog"];

        Assert.Contains("MotorcycleRental.Domain", References(Application));
        Assert.DoesNotContain(References(Application), name => forbidden.Any(name.StartsWith));
    }

    [Fact]
    public void Controllers_talk_to_the_application_and_never_to_the_infrastructure()
    {
        Types().That().ResideInNamespaceMatching(@"^MotorcycleRental\.Api\.Controllers")
            .Should().NotDependOnAny(Types().That().ResideInAssembly(Infrastructure))
            .Check(Code);
    }

    [Theory]
    [InlineData("MotorcycleRental.Domain")]
    [InlineData("MotorcycleRental.Application")]
    [InlineData("MotorcycleRental.Infrastructure")]
    [InlineData("MotorcycleRental.Api")]
    public void The_namespaces_of_a_project_do_not_depend_on_each_other_in_a_cycle(string project)
    {
        SliceRuleDefinition.Slices().Matching(project + ".(*)").Should().BeFreeOfCycles().Check(Code);
    }
}
