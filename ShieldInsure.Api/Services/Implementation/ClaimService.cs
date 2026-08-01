using Final_Insure.DTOs;
using Final_Insure.Models;
using Final_Insure.Repositories.Interfaces;
using Final_Insure.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore; // Required for .SumAsync()
using System.IO;

namespace Final_Insure.Services.Implementations
{
    public class ClaimService : IClaimService
    {
        private readonly IClaimRepository _claimRepo;
        private readonly IWebHostEnvironment _env;
        private readonly ISettlementLogRepository _settlementRepo;
        private readonly AppDbContext _context; // Required for database checks

        public ClaimService(
            IClaimRepository claimRepo,
            ISettlementLogRepository settlementRepo,
            IWebHostEnvironment env,
            AppDbContext context)
        {
            _claimRepo = claimRepo;
            _settlementRepo = settlementRepo;
            _env = env;
            _context = context;
        }

        public async Task<Claim> RegisterClaimAsync(CreateClaimDTO dto, int customerId)
        {
            // =========================================================================
            // BUSINESS LOGIC: Block claims that exceed the remaining policy coverage
            // =========================================================================
            var policy = await _context.Policies.FindAsync(dto.PolicyId);
            if (policy == null) throw new Exception("Policy not found.");

            // Calculate total amount of all previous claims on this policy (ignoring rejected ones)
            var totalExistingClaims = await _context.Claims
                .Where(c => c.PolicyId == dto.PolicyId && c.ClaimStatus != ClaimStatus.Rejected)
                .SumAsync(c => c.ClaimAmount);

            var remainingCoverage = policy.CoverageAmount - totalExistingClaims;

            // THE FIX: If previous claims pushed it below zero, just show $0.
            if (remainingCoverage < 0)
            {
                remainingCoverage = 0;
            }

            if (dto.ClaimAmount > remainingCoverage)
            {
                throw new InvalidOperationException($"Claim Denied. You requested ${dto.ClaimAmount}, but your remaining policy coverage is only ${remainingCoverage}.");
            }// =========================================================================

            var claim = new Claim
            {
                PolicyId = dto.PolicyId,
                CustomerId = customerId,
                ClaimType = dto.ClaimType,
                ClaimAmount = dto.ClaimAmount,
                IncidentDate = dto.IncidentDate,
                Description = dto.Description,
                AccidentAddress = dto.AccidentAddress,

                ClaimStatus = ClaimStatus.Registered,
                SubmittedAt = DateTime.UtcNow,
                ClaimDocuments = new List<ClaimDocument>()
            };

            if (dto.DamagePhoto != null)
            {
                claim.ClaimDocuments.Add(new ClaimDocument
                {
                    DocumentName = "Damage Photo",
                    FilePath = await SaveFileAsync(dto.DamagePhoto),
                    VerificationStatus = VerificationStatus.Pending
                });
            }

            if (dto.FIRDocument != null)
            {
                claim.ClaimDocuments.Add(new ClaimDocument
                {
                    DocumentName = "FIR Copy",
                    FilePath = await SaveFileAsync(dto.FIRDocument),
                    VerificationStatus = VerificationStatus.Pending
                });
            }

            if (dto.GarageReceipt != null)
            {
                claim.ClaimDocuments.Add(new ClaimDocument
                {
                    DocumentName = "Garage Receipt",
                    FilePath = await SaveFileAsync(dto.GarageReceipt),
                    VerificationStatus = VerificationStatus.Pending
                });
            }

            await _claimRepo.AddAsync(claim);
            return claim;
        }

        private async Task<string> SaveFileAsync(IFormFile file)
        {
            if (file == null || file.Length == 0) return string.Empty;

            string uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "claims");
            Directory.CreateDirectory(uploadsFolder);
            string uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
            string fullPath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(fullPath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }

            return $"/uploads/claims/{uniqueFileName}";
        }

        public async Task MoveToSurveyorAsync(AssignSurveyorDTO dto)
        {
            var claim = await _claimRepo.GetByIdAsync(dto.ClaimId);
            if (claim != null)
            {
                claim.ClaimStatus = ClaimStatus.UnderAssessment;
                await _claimRepo.UpdateAsync(claim);
            }
        }

        public async Task ProcessFinalSettlementAsync(ProcessSettlementDTO dto)
        {
            var claim = await _claimRepo.GetByIdAsync(dto.ClaimId);
            if (claim != null)
            {
                claim.ClaimStatus = dto.FinalStatus;
                await _claimRepo.UpdateAsync(claim);

                var settlement = new SettlementLog
                {
                    ClaimId = dto.ClaimId,
                    SettlementAmount = dto.SettlementAmount,
                    SettlementStatus = dto.FinalStatus.ToString(),
                    Remarks = dto.Remarks,
                    ProcessedAt = DateTime.UtcNow
                };
                await _settlementRepo.AddAsync(settlement);
            }
        }
    }
}