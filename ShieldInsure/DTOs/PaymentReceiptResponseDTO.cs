namespace Final_Insure.DTOs
{
    public class PaymentReceiptResponseDTO
    {
        public int ClaimId { get; set; }

        public string CustomerName { get; set; } = string.Empty;

        public string PolicyNumber { get; set; } = string.Empty;

        public string PolicyType { get; set; } = string.Empty;

        public decimal CoverageAmount { get; set; }

        public decimal PremiumAmount { get; set; }

        public decimal ClaimAmount { get; set; }

        public string ClaimStatus { get; set; } = string.Empty;

        public DateTime SubmittedAt { get; set; }
        public decimal SettledAmount { get; set; } 
    }
}