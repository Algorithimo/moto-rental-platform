namespace MotorcycleRental.PaymentSimulator
{
    public sealed class Charge(Guid rentalId, long amountInCents)
    {
        public Guid RentalId => rentalId;
        public long AmountInCents => amountInCents;
    }

    public enum ChargeOutcome { Created, Repeated, AnotherAmount, Refused }

    /// <summary>The charges asked for, in memory: a restart forgets them (D217).</summary>
    public sealed class Charges
    {
        private readonly Dictionary<Guid, Charge> _byRental = [];

        /// <summary>Asks for a charge. <paramref name="toSend"/> is the charge whose event has to be sent now, if any.</summary>
        public ChargeOutcome Ask(Guid rentalId, long amountInCents, bool refuse, out Charge? toSend)
        {
            toSend = null;
            lock (_byRental)
            {
                if (_byRental.TryGetValue(rentalId, out var known))
                    return known.AmountInCents == amountInCents ? ChargeOutcome.Repeated : ChargeOutcome.AnotherAmount;

                _byRental.Add(rentalId, toSend = new Charge(rentalId, amountInCents));
                return ChargeOutcome.Created;
            }
        }
    }
}
