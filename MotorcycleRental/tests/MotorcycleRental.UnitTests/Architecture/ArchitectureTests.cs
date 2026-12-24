using System.Reflection;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using MotorcycleRental.Api.Cors;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Worker;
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
    // A type of its own name: "Program" would be ambiguous the day the worker referenced the API.
    private static readonly Assembly Api = typeof(CorsSettings).Assembly;
    private static readonly Assembly Worker = typeof(WorkerHost).Assembly;

    private static readonly ArchUnitNET.Domain.Architecture Code =
        new ArchLoader().LoadAssemblies(Domain, Application, Infrastructure, Api, Worker).Build();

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

    [Fact]
    public void The_worker_does_not_depend_on_the_API()
    {
        Assert.DoesNotContain("MotorcycleRental.Api", References(Worker));
        Types().That().ResideInAssembly(Worker)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(Api))
            .Check(Code);
    }

    [Fact]
    public void The_worker_holds_no_rule_and_only_hosts()
    {
        // A rule of the business is written with the types of the domain; the compiler records that use as a reference.
        Assert.DoesNotContain("MotorcycleRental.Domain", References(Worker));

        // The only types are the entry point and the host. Left out: what the compiler generates ("<" in the name)
        // and the tracker that the coverage tool adds when it instruments the assembly.
        var declared = Worker.GetTypes()
            .Select(t => t.FullName!)
            .Where(name => !name.Contains('<') && !name.StartsWith("Coverlet."))
            .Order(StringComparer.Ordinal);
        Assert.Equal(["MotorcycleRental.Worker.WorkerHost", "Program"], declared);
    }

    [Theory]
    [InlineData("MotorcycleRental.Domain")]
    [InlineData("MotorcycleRental.Application")]
    [InlineData("MotorcycleRental.Infrastructure")]
    [InlineData("MotorcycleRental.Api")]
    [InlineData("MotorcycleRental.Worker")]
    public void The_namespaces_of_a_project_do_not_depend_on_each_other_in_a_cycle(string project)
    {
        SliceRuleDefinition.Slices().Matching(project + ".(*)").Should().BeFreeOfCycles().Check(Code);
    }
}
