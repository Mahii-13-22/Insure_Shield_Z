using Final_Insure.DTOs;
using Final_Insure.Models;
using Final_Insure.Repositories.Interfaces;
using Final_Insure.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
// removed unused/incorrect namespace import: ShieldInsure.Api.DTOs

namespace ShieldInsure.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CustomerApiController : ControllerBase
    {
        private readonly IPolicyRepository _policyRepo;
        private readonly IClaimService _claimService;
        private readonly AppDbContext _context;

        public CustomerApiController(
            IPolicyRepository policyRepo,
            IClaimService claimService,
            AppDbContext context)
        {
            _policyRepo = policyRepo;
            _claimService = claimService;
            _context = context;
        }

        // ================= Dashboard =================

        [HttpGet("dashboard/{customerId}")]
        public async Task<IActionResult> Dashboard(int customerId)
        {
            var myPolicies = await _context.Policies
                .Where(p => p.CustomerId == customerId)
                .ToListAsync();

            var myClaims = await _context.Claims
                .Where(c => c.CustomerId == customerId)
                .ToListAsync();

            var claimIds = myClaims.Select(c => c.ClaimId).ToList();

            var myAssessments = await _context.Assessments
                .Where(a => claimIds.Contains(a.ClaimId))
                .ToListAsync();

            return Ok(new
            {
                Policies = myPolicies.Select(p => new
                {
                    p.PolicyId,
                    p.PolicyNumber,
                    p.PolicyType,
                    p.CoverageAmount,
                    p.PremiumAmount,
                    p.StartDate,
                    p.EndDate,
                    p.Status,
                    p.VehicleRC,
                    p.ChassisNumber
                }),

                Claims = myClaims.Select(c => new
                {
                    c.ClaimId,
                    c.PolicyId,
                    c.ClaimType,
                    c.ClaimAmount,
                    c.ClaimStatus,
                    c.SubmittedAt,
                    c.IncidentDate,
                    c.Description,
                    c.AccidentAddress,
                    c.OfficerRemarks
                }),

                Assessments = myAssessments.Select(a => new
                {
                    a.AssessmentId,
                    a.ClaimId,
                    a.SurveyorId,
                    a.AssessedAmount,
                    a.AssessmentRemarks,
                    a.CarNumber,
                    a.AccidentMatchesDescription,
                    a.GarageDetails,
                    a.EvidencePhotoPath,
                    a.AssessedAt
                })
            });
        }

        // ================= Buy Policy =================

        [HttpGet("buy-policy")]
        public async Task<IActionResult> BuyPolicy()
        {
            var templates = await _context.Policies
                .Where(p => p.CustomerId == null &&
                            p.Status == PolicyStatus.Active)
                .ToListAsync();

            return Ok(templates);
        }

        // ================= Checkout GET =================

        [HttpGet("checkout/{planId}")]
        public async Task<IActionResult> Checkout(int planId)
        {
            var template = await _context.Policies.FindAsync(planId);

            if (template == null)
                return NotFound("Policy template not found.");

            var dto = new CheckoutDTO
            {
                PlanId = template.PolicyId,
                PlanName = $"{template.PolicyType} Insurance ({template.PolicyNumber})",
                PremiumAmount = template.PremiumAmount,
                CoverageAmount = template.CoverageAmount
            };

            return Ok(dto);
        }

        // ================= Checkout POST =================

        [HttpPost("checkout/{customerId}")]
        public async Task<IActionResult> Checkout(
            int customerId,
            [FromBody] CheckoutDTO dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var template = await _context.Policies.FindAsync(dto.PlanId);

            if (template == null)
                return NotFound("Selected policy template not found.");

            var policy = new Policy
            {
                CustomerId = customerId,
                PolicyNumber = template.PolicyNumber,
                PolicyType = template.PolicyType,
                CoverageAmount = dto.CoverageAmount,
                PremiumAmount = dto.PremiumAmount,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddYears(1),
                VehicleRC = dto.VehicleRC,
                ChassisNumber = dto.ChassisNumber,
                Status = PolicyStatus.Active
            };

            _context.Policies.Add(policy);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Policy purchased successfully.",
                Policy = policy
            });
        }

        // ================= View Policy =================

        [HttpGet("view-policy/{customerId}/{policyId}")]
        public async Task<IActionResult> ViewPolicy(int customerId, int policyId)
        {
            var policy = await _context.Policies
                .FirstOrDefaultAsync(p =>
                    p.PolicyId == policyId &&
                    p.CustomerId == customerId);

            if (policy == null)
                return NotFound("Policy not found.");

            // Map to a response DTO so enum values (Status) are sent as strings
            var response = new ViewPolicyResponseDTO
            {
                PolicyId = policy.PolicyId,
                PolicyNumber = policy.PolicyNumber,
                PolicyType = policy.PolicyType,
                CoverageAmount = policy.CoverageAmount,
                PremiumAmount = policy.PremiumAmount,
                StartDate = policy.StartDate,
                EndDate = policy.EndDate,
                Status = policy.Status.ToString(),
                VehicleRC = policy.VehicleRC,
                ChassisNumber = policy.ChassisNumber
            };

            return Ok(response);
        }

        // ================= File Claim =================

        [HttpGet("file-claim/{customerId}")]
        public async Task<IActionResult> FileClaim(int customerId)
        {
            var policies = await _policyRepo.GetPoliciesByCustomerIdAsync(customerId);

            return Ok(policies);
        }

        [HttpPost("file-claim/{customerId}")]
        public async Task<IActionResult> FileClaim(
                    int customerId,
                    [FromForm] CreateClaimDTO dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                // This will throw an error if the amount is too high!
                await _claimService.RegisterClaimAsync(dto, customerId);

                return Ok(new
                {
                    Message = "Claim submitted successfully."
                });
            }
            catch (InvalidOperationException ex)
            {
                // THIS CATCHES THE COVERAGE ERROR!
                // It sends the exact error message back to your MVC Controller
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                // Catches any other random errors
                return StatusCode(500, "An unexpected error occurred while submitting the claim.");
            }
        }

        // ================= View Claim =================

        [HttpGet("view-claim/{customerId}/{claimId}")]
        public async Task<IActionResult> ViewClaim(int customerId, int claimId)
        {
            var claim = await _context.Claims
                .Include(c => c.Policy)
                .Include(c => c.ClaimDocuments)
                .FirstOrDefaultAsync(c =>
                    c.CustomerId == customerId &&
                    c.ClaimId == claimId);

            if (claim == null)
            {
                return NotFound(new
                {
                    Message = "Claim not found."
                });
            }

            var response = new ViewClaimResponseDTO
            {
                ClaimId = claim.ClaimId,
                ClaimType = claim.ClaimType,
                ClaimAmount = claim.ClaimAmount,
                IncidentDate = claim.IncidentDate,
                Description = claim.Description,
                AccidentAddress = claim.AccidentAddress,
                ClaimStatus = claim.ClaimStatus.ToString(),
                PolicyNumber = claim.Policy.PolicyNumber,
                PolicyType = claim.Policy.PolicyType,
                Documents = claim.ClaimDocuments.Select(d => new DocumentResponseDTO
                {
                    DocumentName = d.DocumentName,
                    FilePath = d.FilePath,
                    VerificationStatus = d.VerificationStatus.ToString()
                }).ToList()
            };

            return Ok(response);
        }

        // ================= Payment Receipt =================

        [HttpGet("payment-receipt/{customerId}/{claimId}")]
        public async Task<IActionResult> PaymentReceipt(int customerId, int claimId)
        {
            var claim = await _context.Claims
                .AsNoTracking()
                .Include(c => c.Customer)
                .Include(c => c.Policy)
                .Include(c => c.SettlementLogs) // <-- 1. ADDED THIS SO IT FETCHES THE SETTLEMENT DATA
                .FirstOrDefaultAsync(c =>
                    c.CustomerId == customerId &&
                    c.ClaimId == claimId);

            if (claim == null)
            {
                return NotFound(new
                {
                    Message = "Receipt not found."
                });
            }

            var response = new PaymentReceiptResponseDTO
            {
                ClaimId = claim.ClaimId,
                CustomerName = claim.Customer?.Username ?? string.Empty,
                PolicyNumber = claim.Policy?.PolicyNumber ?? string.Empty,
                PolicyType = claim.Policy?.PolicyType ?? string.Empty,
                CoverageAmount = claim.Policy?.CoverageAmount ?? 0,
                PremiumAmount = claim.Policy?.PremiumAmount ?? 0,
                ClaimAmount = claim.ClaimAmount,
                ClaimStatus = claim.ClaimStatus.ToString(),
                SubmittedAt = claim.SubmittedAt,

                // <-- 2. ADDED THIS TO GET THE FINAL APPROVED AMOUNT
                SettledAmount = claim.SettlementLogs.OrderByDescending(s => s.ProcessedAt).FirstOrDefault()?.SettlementAmount ?? 0
            };

            return Ok(response);
        }
    }
}