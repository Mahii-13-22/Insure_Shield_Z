using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http; // Required for IFormFile

namespace Final_Insure.DTOs
{
    public class SubmitAssessmentDTO
    {
        [Required]
        public int ClaimId { get; set; }

        [Required]
        public decimal AssessedAmount { get; set; }

        [StringLength(255)]
        public string? AssessmentRemarks { get; set; }

        public string? SurveyorNotes { get; set; }

        [Required]
        public bool AccidentMatchesDescription { get; set; }

        // --- NEW FIELDS TO MATCH THE DATABASE ---
        [Required(ErrorMessage = "Vehicle registration number is required.")]
        [StringLength(50)]
        public string CarNumber { get; set; } = string.Empty;

        [StringLength(255)]
        public string? GarageDetails { get; set; }

        // 1. This catches the actual file from the HTML form
        public IFormFile? EvidenceFile { get; set; }

        // 2. This holds the text path that we will save to the database
        public string? EvidencePhotoPath { get; set; }
    }
}