using System.Reflection;
using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using MotorcycleRental.Api.Cors;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Events;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.PaymentSimulator;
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
    private static readonly Assembly PaymentSimulator = typeof(Simulator).Assembly;

    private static readonly ArchUnitNET.Domain.Architecture Code =
        new ArchLoader().LoadAssemblies(Domain, Application, Infrastructure, Api, Worker, PaymentSimulator).Build();

    private static string[] References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).Order().ToArray();

    [Fact]
    public void The_domain_depends_on_nothing_but_the_base_library()
    {
        // "netstandard" is a facade of the base library; the coverage tool adds it when it instruments the assembly.
        Assert.All(References(Domain), name => Assert.True(name.StartsWith("System.", StringComparison.Ordinal) || name is "netstandard" or "mscorlib", name));
    }

    [Fact]
    public void The_application_depends_on_the_domain_and_on_no_technology_of_the_outside()
    {
        string[] forbidden = ["MotorcycleRental.Infrastructure", "MotorcycleRental.Api", "Microsoft.EntityFrameworkCore", "Npgsql", "RabbitMQ", "Azure.", "Microsoft.AspNetCore", "Serilog", "OpenTelemetry"];

        Assert.Contains("MotorcycleRental.Domain", References(Application));
        Assert.DoesNotContain(References(Application), name => forbidden.Any(name.StartsWith));
    }

    // What reads and stores the entities: the repositories and the unit of work.
    private static bool IsPersistence(System.Type contract) =>
        contract == typeof(IUnitOfWork)
        || new[] { contract }.Concat(contract.GetInterfaces())
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IBaseRepository<>));

    [Fact]
    public void The_interfaces_of_the_domain_are_the_persistence_of_its_entities()
    {
        // IDomainEvent describes a fact of the business; nobody outside implements it.
        var others = Domain.GetTypes()
            .Where(t => t.IsInterface && t != typeof(IDomainEvent) && !IsPersistence(t))
            .Select(t => t.FullName);

        Assert.Empty(others);
    }

    [Fact]
    public void What_the_infrastructure_implements_is_persistence_of_the_domain_or_an_external_service_of_the_application()
    {
        var contracts = Infrastructure.GetTypes()
            .Where(t => t.IsClass)
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.Assembly == Domain || i.Assembly == Application)
            .Select(i => i.IsGenericType ? i.GetGenericTypeDefinition() : i)
            .Distinct()
            .ToList();
        var persistence = contracts.Where(IsPersistence).ToList();
        var externalServices = contracts.Except(persistence).ToList();

        Assert.NotEmpty(persistence);
        Assert.NotEmpty(externalServices);
        Assert.All(persistence, i => Assert.Equal("MotorcycleRental.Domain.Interfaces", i.Namespace));
        Assert.All(externalServices, i => Assert.Equal("MotorcycleRental.Application.ExternalServices", i.Namespace));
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
            .Where(name => !name.Contains('<') && !name.StartsWith("Coverlet.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        Assert.Equal(["MotorcycleRental.Worker.WorkerHost", "Program"], declared);
    }

    [Fact]
    public void The_payment_simulator_and_the_platform_do_not_know_each_other()
    {
        // It stands for a company outside: what they share is the contract of ADR 0012, and no code.
        Assert.DoesNotContain(References(PaymentSimulator), name => name.StartsWith("MotorcycleRental.", StringComparison.Ordinal));
        Assert.All([Domain, Application, Infrastructure, Api, Worker],
            platform => Assert.DoesNotContain("MotorcycleRental.PaymentSimulator", References(platform)));
    }

    [Theory]
    [InlineData("MotorcycleRental.Domain")]
    [InlineData("MotorcycleRental.Application")]
    [InlineData("MotorcycleRental.Infrastructure")]
    [InlineData("MotorcycleRental.Api")]
    [InlineData("MotorcycleRental.Worker")]
    [InlineData("MotorcycleRental.PaymentSimulator")]
    public void The_namespaces_of_a_project_do_not_depend_on_each_other_in_a_cycle(string project)
    {
        SliceRuleDefinition.Slices().Matching(project + ".(*)").Should().BeFreeOfCycles().Check(Code);
    }
}
