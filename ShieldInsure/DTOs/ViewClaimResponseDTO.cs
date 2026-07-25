namespace Final_Insure.DTOs
{
    public class ViewClaimResponseDTO
    {
        public int ClaimId { get; set; }

        public string ClaimType { get; set; } = string.Empty;

        public decimal ClaimAmount { get; set; }

        public DateTime IncidentDate { get; set; }

        public string Description { get; set; } = string.Empty;

        public string AccidentAddress { get; set; } = string.Empty;

        public string ClaimStatus { get; set; } = string.Empty;

        public string PolicyNumber { get; set; } = string.Empty;

        public string PolicyType { get; set; } = string.Empty;

        public List<DocumentResponseDTO> Documents { get; set; } = new();
    }
}