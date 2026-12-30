namespace MotorcycleRental.PaymentSimulator
{
    public sealed class Charge(Guid rentalId, long amountInCents, bool refused)
    {
        public Guid RentalId => rentalId;
        public long AmountInCents => amountInCents;
        public bool Refused => refused;

        /// <summary>Made from the rental, so it is the same after a restart (D217). It has no full stop, which separates the signed parts.</summary>
        public string EventId => $"evt_{rentalId:N}";
    }

    public enum ChargeOutcome { Created, Repeated, AnotherAmount, Refused }

    /// <summary>The charges asked for, in memory: a restart forgets them (D217).</summary>
    public sealed class Charges
    {
        private readonly Dictionary<Guid, Charge> _byRental = [];

        /// <summary>
        /// Asks for a charge. <paramref name="toSend"/> is the charge whose event has to be sent now, if any.
        /// With <paramref name="refuse"/> a new charge is refused, and stays refused; one already accepted is not touched.
        /// </summary>
        public ChargeOutcome Ask(Guid rentalId, long amountInCents, bool refuse, out Charge? toSend)
        {
            toSend = null;
            lock (_byRental)
            {
                if (!_byRental.TryGetValue(rentalId, out var charge))
                {
                    _byRental.Add(rentalId, charge = new Charge(rentalId, amountInCents, refuse));
                    if (refuse) return ChargeOutcome.Refused;

                    toSend = charge;
                    return ChargeOutcome.Created;
                }

                if (charge.Refused) return ChargeOutcome.Refused;
                return charge.AmountInCents == amountInCents ? ChargeOutcome.Repeated : ChargeOutcome.AnotherAmount;
            }
        }
    }
}
