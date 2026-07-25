using Final_Insure.Models;

namespace Final_Insure.DTOs
{


    public class CustomerDashboardResponseDTO
    {
        public List<Policy> Policies { get; set; } = new();

        public List<Claim> Claims { get; set; } = new();

        public List<Assessment> Assessments { get; set; } = new();
    }
}