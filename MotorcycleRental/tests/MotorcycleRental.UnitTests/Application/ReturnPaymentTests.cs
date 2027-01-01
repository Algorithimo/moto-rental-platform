using Microsoft.Extensions.Logging.Abstractions;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Services;
using MotorcycleRental.Application.Validators;
using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Enums;
using MotorcycleRental.UnitTests.Support;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>A return stores the charge that has to be asked for, and nothing else does (#320).</summary>
public class ReturnPaymentTests : IDisposable
{
    // Created on 10 June 2030: it starts on the 11th and is expected back on the 18th
    private static readonly FixedClock Clock = FixedClock.On(2030, 6, 10);
    private static readonly DateTime ExpectedEnd = new(2030, 6, 18);

    private readonly FakeUnitOfWork _unitOfWork = new();

    public void Dispose() => _unitOfWork.Dispose();
    private readonly Rental _rental = Renting.Rental(RentalPlan.Days7, new DateTime(2030, 6, 10));
    private readonly RentalService _service;

    public ReturnPaymentTests()
    {
        _unitOfWork.Rentals.Items.Add(_rental);
        _service = new RentalService(_unitOfWork, new CreateRentalRequestValidator(), new SimulateReturnRequestValidator(),
            new ProcessReturnRequestValidator(), new PageRequestValidator(), NullLogger<RentalService>.Instance, Clock);
    }

    [Fact]
    public async Task A_return_stores_one_payment_in_its_own_commit()
    {
        // what is asked for before the commit is in it: there is one commit, and no other after
        var storedAtTheCommit = 0;
        _unitOfWork.BeforeTheCommit = () => storedAtTheCommit = _unitOfWork.Payments.Items.Count;

        var returned = await _service.ProcessReturnAsync(_rental.Id, new ProcessReturnRequest(ExpectedEnd), Renting.Person);

        Assert.True(returned.Success);
        Assert.Equal((1, 1), (storedAtTheCommit, _unitOfWork.Commits));
        var payment = Assert.Single(_unitOfWork.Payments.Items);
        Assert.Equal((_rental.Id, 21000L), (payment.RentalId, payment.AmountInCents));
    }

    [Fact]
    public async Task A_simulation_or_a_refused_return_stores_no_payment()
    {
        var other = new Caller("bruno", IsAdministrator: false);

        Assert.True((await _service.SimulateReturnAsync(_rental.Id, new SimulateReturnRequest(ExpectedEnd), Renting.Person)).Success);
        await RefusedAsync(ErrorKind.Validation, new ProcessReturnRequest(null), Renting.Person);
        await RefusedAsync(ErrorKind.Refusal, new ProcessReturnRequest(new DateTime(2030, 6, 9)), Renting.Person);
        await RefusedAsync(ErrorKind.NotFound, new ProcessReturnRequest(ExpectedEnd), other);

        Assert.Empty(_unitOfWork.Payments.Items);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    private async Task RefusedAsync(ErrorKind kind, ProcessReturnRequest request, Caller caller) =>
        Assert.Equal(kind, (await _service.ProcessReturnAsync(_rental.Id, request, caller)).Kind);
}
