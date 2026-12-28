using Microsoft.EntityFrameworkCore.Diagnostics;
using MotorcycleRental.Domain.Entities;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// How many rentals the object mapper built from rows. Objects, and not the table in the SQL: a statement that asks
/// whether a rental exists names the table and reads none.
/// </summary>
public sealed class RentalsRead : IMaterializationInterceptor
{
    private int _count;

    public int Count => _count;

    public void Reset() => _count = 0;

    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        if (entity is Rental) Interlocked.Increment(ref _count);
        return entity;
    }
}
