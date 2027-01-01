using MotorcycleRental.Domain.Enums;
using MotorcycleRental.Domain.Exceptions;
using MotorcycleRental.Domain.ValueObjects;

namespace MotorcycleRental.Domain.Entities
{
    public class Driver : BaseEntity
    {
        /// <summary>What an identity provider may write as the id of a person, by the standard of the tokens (OpenID Connect).</summary>
        public const int LongestSubject = 255;

        private readonly List<Rental> _rentals = new();

        /// <summary>The person of the identity provider, tied at the sign-up and for good; null in a driver stored before (#29).</summary>
        public string? Subject { get; }

        /// <summary>The code the platform makes: the id. A driver stored before #29 keeps the one it chose.</summary>
        public string Identifier { get; private set; } = null!;
        public string Name { get; private set; } = null!;
        public ValueObjects.CNPJ CNPJ { get; private set; } = null!;
        public DateTime BirthDate { get; private set; }
        public CNH CNH { get; private set; } = null!;
        public CNHType CNHType { get; private set; }
        public string? CNHImageUrl { get; private set; }

        // Navigation
        public IReadOnlyCollection<Rental> Rentals => _rentals.AsReadOnly();

        protected Driver() { } // EF Core

        public Driver(
            string subject,
            string name,
            string cnpj,
            DateTime birthDate,
            string cnhNumber,
            CNHType cnhType,
            DateTime today)
        {
            Subject = !string.IsNullOrWhiteSpace(subject)
                ? subject
                : throw new ArgumentException("A driver who signs up is a person: the subject cannot be empty", nameof(subject));
            Identifier = Id.ToString();
            SetName(name);
            CNPJ = new ValueObjects.CNPJ(cnpj);
            SetBirthDate(birthDate, today);
            CNH = new CNH(cnhNumber);
            CNHType = cnhType;
        }

        /// <summary>False for everybody when the driver has no person, an empty subject included.</summary>
        public bool BelongsTo(string subject) => Subject is not null && Subject == subject;

        public void UpdateCNHImage(string imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                throw new BusinessRuleException("DRIVER_INVALID",
                    "CNH image URL cannot be empty");

            CNHImageUrl = imageUrl;
            UpdateTimestamp();
        }

        public bool CanRent()
        {
            // Deve ter CNH tipo A ou AB
            return CNHType == CNHType.A || CNHType == CNHType.AB;
        }

        public bool HasActiveRental()
        {
            return _rentals.Any(r => r.Status == RentalStatus.Active);
        }

        /// <summary>Refuses a driver who has no category A, who already has an active rental or who has sent no photo of the licence.</summary>
        public void EnsureCanRent()
        {
            if (!CanRent())
                throw new BusinessRuleException("DRIVER_CANNOT_RENT",
                    "Driver cannot rent. Only drivers with CNH type A or AB are allowed");

            if (HasActiveRental())
                throw new BusinessRuleException("DRIVER_HAS_ACTIVE_RENTAL",
                    "Driver already has an active rental");

            if (CNHImageUrl is null)
                throw new BusinessRuleException("DRIVER_HAS_NO_PHOTO",
                    "The photo of your driving licence was not received. Send it before renting");
        }

        internal void AddRental(Rental rental) => _rentals.Add(rental);

        private void SetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new BusinessRuleException("DRIVER_INVALID",
                    "Name cannot be empty");

            if (name.Length < 3)
                throw new BusinessRuleException("DRIVER_INVALID",
                    "Name must have at least 3 characters");

            Name = name.Trim();
        }

        private void SetBirthDate(DateTime birthDate, DateTime today)
        {
            var minDate = today.Date.AddYears(-100);
            var maxDate = today.Date.AddYears(-18); // Mínimo 18 anos

            // A day of the calendar, as the dates of a rental are: no time of day and no time zone
            var day = DateTime.SpecifyKind(birthDate.Date, DateTimeKind.Unspecified);

            if (day < minDate || day > maxDate)
                throw new BusinessRuleException("DRIVER_INVALID",
                    "Driver must be at least 18 years old");

            BirthDate = day;
        }
    }
}
