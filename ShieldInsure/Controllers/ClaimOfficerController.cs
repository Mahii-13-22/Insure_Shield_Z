using Final_Insure.DTOs;
using Final_Insure.Models;
using Final_Insure.Repositories.Interfaces;
using Final_Insure.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; // <-- ADDED FOR .Include()

namespace Final_Insure.Controllers
{
    [Authorize(Roles = "ClaimOfficer")]
    public class ClaimOfficerController : Controller
    {
        private readonly IClaimRepository _claimRepo;
        private readonly IUserRepository _userRepo;
        private readonly IClaimDocumentRepository _docRepo;
        private readonly IClaimService _claimService;
        private readonly IAssessmentRepository _assessmentRepo;
        private readonly AppDbContext _context; // <-- ADDED

        public ClaimOfficerController(
            IClaimRepository claimRepo,
            IUserRepository userRepo,
            IClaimDocumentRepository docRepo,
            IClaimService claimService,
            IAssessmentRepository assessmentRepo,
            AppDbContext context) // <-- ADDED TO CONSTRUCTOR
        {
            _claimRepo = claimRepo;
            _userRepo = userRepo;
            _docRepo = docRepo;
            _claimService = claimService;
            _assessmentRepo = assessmentRepo;
            _context = context; // <-- ADDED
        }

        // 1. GET: Show claims needing attention
        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            // THE FIX: Use _context to ensure we fetch the SettlementLogs for the Dashboard table!
            var allClaims = await _context.Claims
                .Include(c => c.SettlementLogs)
                .ToListAsync();

            return View(allClaims);
        }

        // 2. GET: Show the full details of a specific claim AND the Assignment Dropdown
        [HttpGet]
        public async Task<IActionResult> ClaimDetails(int claimId)
        {
            var claim = await _claimRepo.GetByIdAsync(claimId);
            if (claim == null) return NotFound();

            var allSurveyors = await _userRepo.GetUsersByRoleAsync(UserRole.Surveyor);
            ViewBag.AvailableSurveyors = allSurveyors.Where(u => u.IsApproved).ToList();

            return View(claim);
        }

        // 3. POST: Assign the claim to the chosen Surveyor
        [HttpPost]
        public async Task<IActionResult> AssignSurveyor(int claimId, int surveyorId)
        {
            var dto = new AssignSurveyorDTO
            {
                ClaimId = claimId,
                SurveyorId = surveyorId
            };

            await _claimService.MoveToSurveyorAsync(dto);

            TempData["SuccessMessage"] = $"Claim #{claimId} has been successfully assigned to the Surveyor.";
            return RedirectToAction("Dashboard");
        }

        // 3A. GET: View Documents before assignment
        [HttpGet]
        public async Task<IActionResult> ViewDocuments(int claimId)
        {
            var claim = await _claimRepo.GetByIdAsync(claimId);
            if (claim == null) return NotFound();

            return View(claim);
        }

        // 3B. POST: Reject claim due to bad documents
        [HttpPost]
        public async Task<IActionResult> RejectInvalidDocs(int ClaimId, string Reason)
        {
            if (ClaimId <= 0 || string.IsNullOrEmpty(Reason))
            {
                TempData["ErrorMessage"] = "Invalid request.";
                return RedirectToAction("Dashboard");
            }

            var claim = await _claimRepo.GetByIdAsync(ClaimId);
            if (claim == null) return NotFound();

            claim.OfficerRemarks = Reason + " - Docs are inappropriate, please file a new claim with correct docs.";
            claim.ClaimStatus = ClaimStatus.Rejected;

            await _claimRepo.UpdateAsync(claim);

            TempData["SuccessMessage"] = $"Claim #{ClaimId} rejected due to inappropriate documents. The customer must file a new claim.";
            return RedirectToAction("Dashboard");
        }

        // 4. GET: Form for final approval/rejection
        [HttpGet]
        public async Task<IActionResult> ProcessSettlement(int claimId)
        {
            // THE FIX: Use _context to bring in both ClaimDocuments and FraudChecks
            var claim = await _context.Claims
                .Include(c => c.ClaimDocuments)
                .Include(c => c.FraudChecks)
                .FirstOrDefaultAsync(c => c.ClaimId == claimId);

            if (claim == null) return NotFound();

            var assessment = await _assessmentRepo.GetAssessmentByClaimIdAsync(claimId);

            ViewBag.ClaimData = claim;
            ViewBag.AssessmentData = assessment;

            decimal suggestedAmount = assessment != null ? assessment.AssessedAmount : claim.ClaimAmount;

            var dto = new ProcessSettlementDTO
            {
                ClaimId = claimId,
                SettlementAmount = suggestedAmount
            };

            return View(dto);
        }
        // 5. POST: Finalize the claim
        [HttpPost]
        public async Task<IActionResult> ProcessSettlement(ProcessSettlementDTO dto)
        {
            if (!ModelState.IsValid) return View(dto);

            await _claimService.ProcessFinalSettlementAsync(dto);

            TempData["SuccessMessage"] = $"Claim has been {dto.FinalStatus}!";
            return RedirectToAction("Dashboard");
        }

        // 6. POST: Update a specific document's verification status (Verified / Rejected)
        [HttpPost]
        public async Task<IActionResult> UpdateDocumentStatus(int documentId, VerificationStatus status)
        {
            var doc = await _docRepo.GetByIdAsync(documentId);
            if (doc == null) return NotFound();

            doc.VerificationStatus = status;
            await _docRepo.UpdateAsync(doc);

            TempData["SuccessMessage"] = "Document status updated.";
            return RedirectToAction("ProcessSettlement", new { claimId = doc.ClaimId });
        }

        // 7. POST: Reject a claim immediately
        [HttpPost]
        public async Task<IActionResult> RejectClaim(int claimId, string? reason)
        {
            var claim = await _claimRepo.GetByIdAsync(claimId);
            if (claim == null) return NotFound();

            claim.ClaimStatus = ClaimStatus.Rejected;
            await _claimRepo.UpdateAsync(claim);

            TempData["ErrorMessage"] = "Claim has been rejected due to invalid documentation.";
            return RedirectToAction("Dashboard");
        }

        // GET: View Final Settlement/Payment Receipt
        [HttpGet]
        public async Task<IActionResult> PaymentReceipt(int claimId)
        {
            // THE FIX: Added .Include() so the Receipt knows the final SettlementAmount
            var claim = await _context.Claims
                .Include(c => c.SettlementLogs)
                .FirstOrDefaultAsync(c => c.ClaimId == claimId);

            if (claim == null) return NotFound();

            return View(claim);
        }
    }
}