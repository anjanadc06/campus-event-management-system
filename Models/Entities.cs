using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CampusEvents.Models;

// ------------------------------------------------------------------
//  ENUMS  (stored as readable text in SQL Server, e.g. "Student")
// ------------------------------------------------------------------
public enum UserRole { Student, Staff, Admin }
public enum EventStatus { Scheduled, Cancelled }
public enum RegistrationStatus { Registered, Waitlisted, Cancelled, Attended, PendingPayment }
public enum InvoiceStatus { Unpaid, Paid, Cancelled, Refunded }
public enum PaymentStatus { Success, Failed }
public enum NotificationChannel { InApp, Email, Sms }
public enum EnquiryStatus { Open, Answered }

// ------------------------------------------------------------------
//  USERS  - students, lecturers/staff (organizers) and administrators
// ------------------------------------------------------------------
public class User
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required, StringLength(150), EmailAddress]
    public string Email { get; set; } = "";

    [Required, StringLength(300)]
    public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; } = UserRole.Student;

    [StringLength(20)]
    public string? MatricOrStaffNo { get; set; }

    [StringLength(100)]
    public string? Department { get; set; }

    [StringLength(20)]
    public string? ContactNumber { get; set; }

    // Bank details - used to process refunds for paid events
    [StringLength(60)]
    public string? BankName { get; set; }

    [StringLength(100)]
    public string? BankAccountHolder { get; set; }

    [StringLength(20), RegularExpression(@"^\d{8,20}$", ErrorMessage = "Account number must be 8-20 digits.")]
    public string? BankAccountNumber { get; set; }

    public bool EmailNotifications { get; set; } = true;
    public bool SmsNotifications { get; set; } = false;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastLoginAt { get; set; }

    public ICollection<Event> OrganizedEvents { get; set; } = new List<Event>();
    public ICollection<Registration> Registrations { get; set; } = new List<Registration>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}

// ------------------------------------------------------------------
//  CATEGORIES - Seminar, Workshop, Sports, Club Activity ...
// ------------------------------------------------------------------
public class Category
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string Name { get; set; } = "";

    [StringLength(250)]
    public string? Description { get; set; }

    [StringLength(7)]
    public string ColorHex { get; set; } = "#0d6efd";

    [StringLength(40)]
    public string Icon { get; set; } = "bi-calendar-event";

    public ICollection<Event> Events { get; set; } = new List<Event>();
}

// ------------------------------------------------------------------
//  EVENTS
// ------------------------------------------------------------------
public class Event
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [Required, StringLength(4000)]
    public string Description { get; set; } = "";

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int OrganizerId { get; set; }
    public User? Organizer { get; set; }

    [Required, StringLength(150)]
    public string Venue { get; set; } = "";

    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public DateTime? RegistrationDeadline { get; set; }

    [Range(1, 5000)]
    public int Capacity { get; set; }

    /// <summary>Registration fee in RM. 0 = free event.</summary>
    [Column(TypeName = "decimal(10,2)"), Range(0, 10000)]
    public decimal Fee { get; set; }

    [StringLength(100)]
    public string? SpeakerName { get; set; }

    /// <summary>Prerequisite: the user must have ATTENDED this earlier event first.</summary>
    public int? PrerequisiteEventId { get; set; }
    public Event? PrerequisiteEvent { get; set; }

    /// <summary>Eligibility: only users from this faculty/department may register (null = open to all).</summary>
    [StringLength(100)]
    public string? EligibleDepartment { get; set; }

    public EventStatus Status { get; set; } = EventStatus.Scheduled;

    [StringLength(500)]
    public string? CancellationReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Registration> Registrations { get; set; } = new List<Registration>();
    public ICollection<EventResource> Resources { get; set; } = new List<EventResource>();
    public ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
    public ICollection<Enquiry> Enquiries { get; set; } = new List<Enquiry>();

    // Helper properties (not stored in the database)
    [NotMapped] public bool IsPaid => Fee > 0;
    [NotMapped] public bool IsPast => EndDateTime < DateTime.Now;
    [NotMapped] public bool IsCancelled => Status == EventStatus.Cancelled;
    [NotMapped]
    public bool RegistrationOpen =>
        Status == EventStatus.Scheduled &&
        StartDateTime > DateTime.Now &&
        (RegistrationDeadline == null || RegistrationDeadline >= DateTime.Now);
}

// ------------------------------------------------------------------
//  EVENT RESOURCES - uploaded PDFs, brochures, slides, images
// ------------------------------------------------------------------
public class EventResource
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }

    [Required, StringLength(255)]
    public string OriginalFileName { get; set; } = "";

    [Required, StringLength(255)]
    public string StoredFileName { get; set; } = "";

    [StringLength(100)]
    public string ContentType { get; set; } = "application/octet-stream";

    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.Now;
}

// ------------------------------------------------------------------
//  REGISTRATIONS - one row per user per event
// ------------------------------------------------------------------
public class Registration
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    public RegistrationStatus Status { get; set; } = RegistrationStatus.Registered;

    [StringLength(500)]
    public string? Remarks { get; set; }   // e.g. dietary needs, accessibility, T-shirt size

    public DateTime RegisteredAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<RegistrationLog> Logs { get; set; } = new List<RegistrationLog>();
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
}

// ------------------------------------------------------------------
//  REGISTRATION LOGS - audit trail of every change to a registration
// ------------------------------------------------------------------
public class RegistrationLog
{
    public int Id { get; set; }
    public int RegistrationId { get; set; }
    public Registration? Registration { get; set; }

    [Required, StringLength(50)]
    public string Action { get; set; } = "";   // Registered, Waitlisted, Updated, Cancelled, Promoted, Attended...

    [StringLength(1000)]
    public string? Details { get; set; }

    public int? PerformedByUserId { get; set; }
    public User? PerformedBy { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.Now;
}

// ------------------------------------------------------------------
//  ENQUIRIES - questions sent to an event organizer
// ------------------------------------------------------------------
public class Enquiry
{
    public int Id { get; set; }
    public int? EventId { get; set; }          // null = general "Contact Us" enquiry to the admin office
    public Event? Event { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    [Required, StringLength(150)]
    public string Subject { get; set; } = "";

    [Required, StringLength(2000)]
    public string Message { get; set; } = "";

    [StringLength(2000)]
    public string? Reply { get; set; }

    public EnquiryStatus Status { get; set; } = EnquiryStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? RepliedAt { get; set; }
}

// ------------------------------------------------------------------
//  FEEDBACK - post-event evaluation form
// ------------------------------------------------------------------
public class Feedback
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    [Range(1, 5)] public int OverallRating { get; set; }
    [Range(1, 5)] public int ContentRating { get; set; }
    [Range(1, 5)] public int SpeakerRating { get; set; }        // evaluation of teaching / facilitation
    [Range(1, 5)] public int OrganizationRating { get; set; }
    [Range(1, 5)] public int VenueRating { get; set; }
    public bool WouldRecommend { get; set; }

    [StringLength(1000)]
    public string? Comments { get; set; }

    public DateTime SubmittedAt { get; set; } = DateTime.Now;
}

// ------------------------------------------------------------------
//  NOTIFICATIONS - in-app, email and SMS messages sent to a user
// ------------------------------------------------------------------
public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int? EventId { get; set; }
    public Event? Event { get; set; }

    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;

    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [Required, StringLength(2000)]
    public string Message { get; set; } = "";

    [StringLength(300)]
    public string DeliveryStatus { get; set; } = "Delivered";

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// ------------------------------------------------------------------
//  INVOICES - issued when a user registers for a paid event
// ------------------------------------------------------------------
public class Invoice
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string InvoiceNo { get; set; } = "";

    public int RegistrationId { get; set; }
    public Registration? Registration { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Unpaid;
    public DateTime IssuedAt { get; set; } = DateTime.Now;
    public DateTime DueDate { get; set; }

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<AdjustmentNote> AdjustmentNotes { get; set; } = new List<AdjustmentNote>();
}

// ------------------------------------------------------------------
//  PAYMENTS - attempts made through the (dummy) payment gateway
// ------------------------------------------------------------------
public class Payment
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    [Required, StringLength(20)]
    public string ReceiptNo { get; set; } = "";

    [Required, StringLength(40)]
    public string TransactionRef { get; set; } = "";

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    [Required, StringLength(30)]
    public string Method { get; set; } = "Card";     // Card, FPX Online Banking, E-Wallet

    [StringLength(4)]
    public string? CardLast4 { get; set; }

    public PaymentStatus Status { get; set; }

    [StringLength(200)]
    public string? GatewayMessage { get; set; }

    public DateTime PaidAt { get; set; } = DateTime.Now;
}

// ------------------------------------------------------------------
//  ADJUSTMENT NOTES - credit notes (refund / void) and debit notes
// ------------------------------------------------------------------
public class AdjustmentNote
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string NoteNo { get; set; } = "";

    public int InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    [Required, StringLength(10)]
    public string NoteType { get; set; } = "Credit";   // Credit = money back to the student, Debit = extra charge

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    [Required, StringLength(300)]
    public string Reason { get; set; } = "";

    [StringLength(100)]
    public string RefundStatus { get; set; } = "Processed";

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
