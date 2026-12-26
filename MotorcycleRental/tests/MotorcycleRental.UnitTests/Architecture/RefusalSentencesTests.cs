using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using MotorcycleRental.Api.Cors;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Infrastructure.Data;
using MotorcycleRental.Worker;

namespace MotorcycleRental.UnitTests.Architecture;

/// <summary>
/// A refusal says what happened and what to do (#181). A sentence that only says "an error occurred" says neither, so
/// no code of the product may carry one. The texts are read from the compiled projects, where a sentence is found
/// whatever class holds it.
/// </summary>
public class RefusalSentencesTests
{
    /// <summary>The answer 500: the system could not do the work and tells nothing of why (ADR 0007).</summary>
    private const string OfTheAnswer500 = "An error occurred while processing your request";

    [Fact]
    public void No_text_of_the_product_says_only_that_an_error_occurred_except_the_answer_500()
    {
        System.Type[] projects = [typeof(Rental), typeof(RentalService), typeof(AppDbContext), typeof(CorsSettings), typeof(WorkerHost)];

        var generic = projects
            .SelectMany(type => TextsOf(type.Assembly.Location))
            .Where(text => text.Contains("An error occurred", StringComparison.OrdinalIgnoreCase));

        // Found once, so the reading of the texts is known to work
        Assert.Equal([OfTheAnswer500], generic);
    }

    /// <summary>Every string written in the code of an assembly, as the compiler stored it.</summary>
    private static List<string> TextsOf(string assembly)
    {
        using var file = new PEReader(File.OpenRead(assembly));
        var metadata = file.GetMetadataReader();
        var texts = new List<string>();

        // The first entry of the heap is the empty one; the walk starts after it and ends at a nil handle
        for (var handle = metadata.GetNextHandle(MetadataTokens.UserStringHandle(0)); !handle.IsNil; handle = metadata.GetNextHandle(handle))
        {
            texts.Add(metadata.GetUserString(handle));
        }

        return texts;
    }
}
