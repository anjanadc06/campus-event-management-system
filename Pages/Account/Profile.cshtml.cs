using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Account;

public class ProfileModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    public ProfileModel(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    public User CurrentUser { get; set; } = null!;
    [BindProperty] public ProfileInput Input { get; set; } = new();
    [BindProperty] public BankInput Bank { get; set; } = new();

    public static readonly string[] Banks =
        { "Maybank", "CIMB Bank", "Public Bank", "RHB Bank", "Hong Leong Bank", "AmBank", "Bank Islam", "BSN", "UOB Malaysia" };

    public class ProfileInput
    {
        [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
        [Required, EmailAddress, StringLength(150)] public string Email { get; set; } = "";
        [Phone, StringLength(20), Display(Name = "Contact number")] public string? ContactNumber { get; set; }
        [Required, StringLength(100)] public string Department { get; set; } = "";
        [Display(Name = "E-mail notifications")] public bool EmailNotifications { get; set; }
        [Display(Name = "SMS notifications")] public bool SmsNotifications { get; set; }
    }

    public class BankInput
    {
        [Required, Display(Name = "Bank")] public string BankName { get; set; } = "";
        [Required, StringLength(100), Display(Name = "Account holder name")] public string AccountHolder { get; set; } = "";
        [Required, RegularExpression(@"^\d{8,20}$", ErrorMessage = "Account number must be 8-20 digits.")]
        [Display(Name = "Account number")] public string AccountNumber { get; set; } = "";
    }

    private async Task<bool> LoadAsync()
    {
        var u = await _db.Users.FindAsync(User.GetUserId());
        if (u == null) return false;
        CurrentUser = u;
        return true;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync()) return RedirectToPage("/Account/Login");
        Input = new ProfileInput
        {
            FullName = CurrentUser.FullName, Email = CurrentUser.Email, ContactNumber = CurrentUser.ContactNumber,
            Department = CurrentUser.Department ?? "", EmailNotifications = CurrentUser.EmailNotifications,
            SmsNotifications = CurrentUser.SmsNotifications
        };
        Bank = new BankInput
        {
            BankName = CurrentUser.BankName ?? "", AccountHolder = CurrentUser.BankAccountHolder ?? CurrentUser.FullName,
            AccountNumber = ""
        };
        return Page();
    }

    // ---- Update personal details ----
    public async Task<IActionResult> OnPostProfileAsync()
    {
        if (!await LoadAsync()) return RedirectToPage("/Account/Login");
        // Only validate the form that was submitted (each form posts one group of fields)
        foreach (var k in ModelState.Keys.Where(k => !k.StartsWith("Input.")).ToList()) ModelState.Remove(k);
        if (!ModelState.IsValid) return Page();

        var email = Input.Email.Trim().ToLower();
        if (email != CurrentUser.Email && await _db.Users.AnyAsync(u => u.Email == email && u.Id != CurrentUser.Id))
        {
            ModelState.AddModelError("Input.Email", "This e-mail is already used by another account.");
            return Page();
        }
        if (Input.SmsNotifications && string.IsNullOrWhiteSpace(Input.ContactNumber))
        {
            ModelState.AddModelError("Input.ContactNumber", "A contact number is required for SMS notifications.");
            return Page();
        }

        CurrentUser.FullName = Input.FullName.Trim();
        CurrentUser.Email = email;
        CurrentUser.ContactNumber = Input.ContactNumber;
        CurrentUser.Department = Input.Department;
        CurrentUser.EmailNotifications = Input.EmailNotifications;
        CurrentUser.SmsNotifications = Input.SmsNotifications;
        await _db.SaveChangesAsync();

        await AuthHelper.SignInAsync(HttpContext, CurrentUser);   // refresh name/e-mail in the login cookie
        TempData["Success"] = "Profile updated successfully.";
        return RedirectToPage();
    }

    // ---- Update bank details (for refunds) ----
    public async Task<IActionResult> OnPostBankAsync()
    {
        if (!await LoadAsync()) return RedirectToPage("/Account/Login");
        foreach (var k in ModelState.Keys.Where(k => !k.StartsWith("Bank.")).ToList()) ModelState.Remove(k);
        if (!ModelState.IsValid) return Page();

        CurrentUser.BankName = Bank.BankName;
        CurrentUser.BankAccountHolder = Bank.AccountHolder.Trim();
        CurrentUser.BankAccountNumber = Bank.AccountNumber;

        // Any refunds that were waiting for bank details can now be processed
        var pending = await _db.AdjustmentNotes.Include(n => n.Invoice)
            .Where(n => n.Invoice!.UserId == CurrentUser.Id && n.RefundStatus.StartsWith("Pending")).ToListAsync();
        foreach (var n in pending) n.RefundStatus = $"Processed to {Bank.BankName} ****{Bank.AccountNumber[^4..]}";
        await _db.SaveChangesAsync();

        await _notify.NotifyAsync(CurrentUser, "Bank details updated",
            $"Your refund bank account was changed to {Bank.BankName} ****{Bank.AccountNumber[^4..]}. " +
            "If you did not make this change, contact the administrator immediately.");

        TempData["Success"] = "Bank details saved." + (pending.Count > 0 ? $" {pending.Count} pending refund(s) processed." : "");
        return RedirectToPage();
    }
}
