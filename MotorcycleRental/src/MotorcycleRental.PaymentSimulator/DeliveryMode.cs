namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>What a test chooses about the next deliveries. The names are the ones of the address of the controls, with a small first letter.</summary>
    public enum DeliveryMode
    {
        /// <summary>As docs/adr/0012-payment-events-and-live-updates.md says.</summary>
        Normal,

        /// <summary>A new charge is refused for good, so it has no event.</summary>
        Refuse,

        /// <summary>After the event was acknowledged it is sent once more.</summary>
        Twice,

        /// <summary>The event of a charge waits until the one of the next charge was sent.</summary>
        OutOfOrder,

        /// <summary>Signed with a secret that nobody has.</summary>
        InvalidSignature,

        /// <summary>Signed with the right secret and a time of one hour before.</summary>
        OldEvent
    }

    /// <summary>The mode in use: one at a time, for every charge, until it is changed (D219).</summary>
    public sealed class ModeInUse
    {
        private volatile DeliveryMode _current;

        public DeliveryMode Current { get => _current; set => _current = value; }
    }
}
