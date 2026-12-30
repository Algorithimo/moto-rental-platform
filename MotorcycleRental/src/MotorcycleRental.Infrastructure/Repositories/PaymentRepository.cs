using MotorcycleRental.Domain.Entities;
using MotorcycleRental.Domain.Interfaces;
using MotorcycleRental.Infrastructure.Data;

namespace MotorcycleRental.Infrastructure.Repositories
{
    public class PaymentRepository(AppDbContext context) : BaseRepository<Payment>(context), IPaymentRepository
    {
    }
}
