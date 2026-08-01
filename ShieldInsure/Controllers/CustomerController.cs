using Final_Insure.DTOs;
using Final_Insure.Models;
using Final_Insure.Repositories.Interfaces;
using Final_Insure.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Final_Insure.Controllers
{

    [Authorize(Roles = "Customer")]
    public class CustomerController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory; 

        public CustomerController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        // Centralized JSON options (case-insensitive + enum-as-string) for all HTTP client JSON calls
        private JsonSerializerOptions CreateJsonOptions()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }



        // Helper method to get the logged-in user's ID securely from the cookie
        private int GetCurrentUserId()
        {
            return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
        }


        // GET: Customer Dashboard
        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            int customerId = GetCurrentUserId();

            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var response = await client.GetAsync($"api/CustomerApi/dashboard/{customerId}");

            if (!response.IsSuccessStatusCode)
            {
                return View(new List<Final_Insure.Models.Claim>());
            }

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
            // Allow enum values serialized as strings on the API to be deserialized into local enums
            options.Converters.Add(new JsonStringEnumConverter());

            var dashboard = await response.Content.ReadFromJsonAsync<CustomerDashboardResponseDTO>(options);

            ViewBag.Policies = dashboard!.Policies;
            ViewBag.Assessments = dashboard.Assessments;

            return View(dashboard.Claims);
        }

        // 2. GET: Show the Form to File a Claim
        [HttpGet]
        public async Task<IActionResult> FileClaim()
        {
            int customerId = GetCurrentUserId();

            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var options = CreateJsonOptions();

            var policies = await client.GetFromJsonAsync<List<Policy>>(
                $"api/CustomerApi/file-claim/{customerId}",
                options);

            ViewBag.ActivePolicies = policies;

            return View();
        }

        // 3. POST: Process the New Claim
        [HttpPost]
        public async Task<IActionResult> FileClaim(CreateClaimDTO dto)
        {
            int customerId = GetCurrentUserId();

            if (!ModelState.IsValid)
            {
                var client = _httpClientFactory.CreateClient("ShieldInsureApi");
                var options = CreateJsonOptions();
                ViewBag.ActivePolicies = await client.GetFromJsonAsync<List<Policy>>
                (
                    $"api/CustomerApi/file-claim/{customerId}",
                    options
                );
                return View(dto);
            }

            var apiClient = _httpClientFactory.CreateClient("ShieldInsureApi");
            using var form = new MultipartFormDataContent();

            form.Add(new StringContent(dto.PolicyId.ToString()), nameof(dto.PolicyId));
            form.Add(new StringContent(dto.ClaimType), nameof(dto.ClaimType));
            form.Add(new StringContent(dto.ClaimAmount.ToString()), nameof(dto.ClaimAmount));
            form.Add(new StringContent(dto.IncidentDate.ToString("o")), nameof(dto.IncidentDate));
            form.Add(new StringContent(dto.Description), nameof(dto.Description));
            form.Add(new StringContent(dto.AccidentAddress), nameof(dto.AccidentAddress));

            if (dto.DamagePhoto != null)
            {
                form.Add(
                    new StreamContent(dto.DamagePhoto.OpenReadStream()),
                    nameof(dto.DamagePhoto),
                    dto.DamagePhoto.FileName);
            }

            if (dto.FIRDocument != null)
            {
                form.Add(
                    new StreamContent(dto.FIRDocument.OpenReadStream()),
                    nameof(dto.FIRDocument),
                    dto.FIRDocument.FileName);
            }

            if (dto.GarageReceipt != null)
            {
                form.Add(
                    new StreamContent(dto.GarageReceipt.OpenReadStream()),
                    nameof(dto.GarageReceipt),
                    dto.GarageReceipt.FileName);
            }

            var response = await apiClient.PostAsync(
                $"api/CustomerApi/file-claim/{customerId}",
                form);

            if (!response.IsSuccessStatusCode)
            {
                // Read the exact error message sent back from the API
                var errorMessage = await response.Content.ReadAsStringAsync();

                // If it contains the error we wrote in the ClaimService, attach it to ClaimAmount
                if (!string.IsNullOrEmpty(errorMessage) && errorMessage.Contains("remaining policy coverage"))
                {
                    ModelState.AddModelError("ClaimAmount", errorMessage);
                }
                else
                {
                    ModelState.AddModelError("", "Unable to submit claim. Please check your details.");
                }

                // THE FIX: Adding the JSON options to prevent the Enum deserialization crash
                var options = CreateJsonOptions();

                ViewBag.ActivePolicies = await apiClient.GetFromJsonAsync<List<Policy>>
                (
                    $"api/CustomerApi/file-claim/{customerId}",
                    options
                );

                return View(dto);
            }

            TempData["SuccessMessage"] = "Claim submitted successfully.";
            return RedirectToAction(nameof(Dashboard));
        }

        // 4. GET: Show the Insurance Catalog
        [HttpGet]
        public async Task<IActionResult> BuyPolicy()
        {
            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var options = CreateJsonOptions();

            var templates = await client.GetFromJsonAsync<List<Policy>>(
                "api/CustomerApi/buy-policy",
                options);

            return View(templates);
        }

        [HttpGet]
        public async Task<IActionResult> Checkout(int planId)
        {
            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var dto = await client.GetFromJsonAsync<CheckoutDTO>(
                $"api/CustomerApi/checkout/{planId}");

            if (dto == null)
                return NotFound();

            return View(dto);
        }

        // 6. POST: Process the Payment and Issue the Policy
        [HttpPost]
        public async Task<IActionResult> Checkout(CheckoutDTO dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            int customerId = GetCurrentUserId();

            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var response = await client.PostAsJsonAsync(
                $"api/CustomerApi/checkout/{customerId}",
                dto);

            if (!response.IsSuccessStatusCode)
            {
                ModelState.AddModelError("", "Unable to purchase policy.");
                return View(dto);
            }

            TempData["SuccessMessage"] = "Payment successful! Your policy is now active.";

            return RedirectToAction(nameof(Dashboard));
        }

        // GET: View a single policy's details
        [HttpGet]
        public async Task<IActionResult> ViewPolicy(int id)
        {
            int customerId = GetCurrentUserId();

            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var policy = await client.GetFromJsonAsync<ViewPolicyResponseDTO>(
                $"api/CustomerApi/view-policy/{customerId}/{id}");

            if (policy == null)
                return NotFound();

            return View(policy);
        }

        // GET: View a single claim's details AND uploaded documents
        [HttpGet]
        public async Task<IActionResult> ViewClaim(int id)
        {
            int customerId = GetCurrentUserId();

            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var claim = await client.GetFromJsonAsync<ViewClaimResponseDTO>(
                $"api/CustomerApi/view-claim/{customerId}/{id}");

            if (claim == null)
                return NotFound();

            return View(claim);
        }

        // GET: View Final Settlement/Payment Receipt for the Customer
        [HttpGet]
        public async Task<IActionResult> PaymentReceipt(int claimId)
        {
            int customerId = GetCurrentUserId();

            var client = _httpClientFactory.CreateClient("ShieldInsureApi");

            var receipt = await client.GetFromJsonAsync<PaymentReceiptResponseDTO>(
                $"api/CustomerApi/payment-receipt/{customerId}/{claimId}");

            if (receipt == null)
                return NotFound();

            return View(receipt);
        }
    }
}