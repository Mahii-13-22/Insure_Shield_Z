namespace Final_Insure.DTOs
{
    public class ViewPolicyResponseDTO
    {
        public int PolicyId { get; set; }

        public string PolicyNumber { get; set; } = string.Empty;

        public string PolicyType { get; set; } = string.Empty;

        public decimal CoverageAmount { get; set; }

        public decimal PremiumAmount { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public string Status { get; set; } = string.Empty;

        public string? VehicleRC { get; set; }

        public string? ChassisNumber { get; set; }
    }
}