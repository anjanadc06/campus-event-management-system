using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Data;

/// <summary>
/// The Entity Framework Core database context. Each DbSet becomes one table
/// in the Microsoft SQL Server database "CampusEventsDB".
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventResource> EventResources => Set<EventResource>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<RegistrationLog> RegistrationLogs => Set<RegistrationLog>();
    public DbSet<Enquiry> Enquiries => Set<Enquiry>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<AdjustmentNote> AdjustmentNotes => Set<AdjustmentNote>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ---------- USERS ----------
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        });

        // ---------- CATEGORIES ----------
        b.Entity<Category>().HasIndex(c => c.Name).IsUnique();

        // ---------- EVENTS ----------
        b.Entity<Event>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.StartDateTime);
            e.HasIndex(x => new { x.CategoryId, x.StartDateTime });

            // CHECK constraints enforced by SQL Server itself
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Event_Capacity", "[Capacity] > 0");
                t.HasCheckConstraint("CK_Event_Fee", "[Fee] >= 0");
                t.HasCheckConstraint("CK_Event_Dates", "[EndDateTime] > [StartDateTime]");
            });

            e.HasOne(x => x.PrerequisiteEvent).WithMany()
             .HasForeignKey(x => x.PrerequisiteEventId).OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Category).WithMany(c => c.Events)
             .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Organizer).WithMany(u => u.OrganizedEvents)
             .HasForeignKey(x => x.OrganizerId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- EVENT RESOURCES ----------
        b.Entity<EventResource>()
         .HasOne(r => r.Event).WithMany(e => e.Resources)
         .HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);

        // ---------- REGISTRATIONS ----------
        b.Entity<Registration>(e =>
        {
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(r => new { r.UserId, r.Status });
            // A user can only hold ONE registration row per event
            e.HasIndex(r => new { r.EventId, r.UserId }).IsUnique();

            e.HasOne(r => r.Event).WithMany(ev => ev.Registrations)
             .HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.User).WithMany(u => u.Registrations)
             .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- REGISTRATION LOGS ----------
        b.Entity<RegistrationLog>(e =>
        {
            e.HasOne(l => l.Registration).WithMany(r => r.Logs)
             .HasForeignKey(l => l.RegistrationId).OnDelete(DeleteBehavior.Cascade);

            e.HasOne(l => l.PerformedBy).WithMany()
             .HasForeignKey(l => l.PerformedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- ENQUIRIES ----------
        b.Entity<Enquiry>(e =>
        {
            e.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(q => q.Event).WithMany(ev => ev.Enquiries)
             .HasForeignKey(q => q.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(q => q.User).WithMany()
             .HasForeignKey(q => q.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- FEEDBACK ----------
        b.Entity<Feedback>(e =>
        {
            e.HasIndex(f => new { f.EventId, f.UserId }).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Feedback_Overall", "[OverallRating] BETWEEN 1 AND 5");
                t.HasCheckConstraint("CK_Feedback_Content", "[ContentRating] BETWEEN 1 AND 5");
                t.HasCheckConstraint("CK_Feedback_Speaker", "[SpeakerRating] BETWEEN 1 AND 5");
                t.HasCheckConstraint("CK_Feedback_Organization", "[OrganizationRating] BETWEEN 1 AND 5");
                t.HasCheckConstraint("CK_Feedback_Venue", "[VenueRating] BETWEEN 1 AND 5");
            });
            e.HasOne(f => f.Event).WithMany(ev => ev.Feedbacks)
             .HasForeignKey(f => f.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(f => f.User).WithMany()
             .HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- INVOICES / PAYMENTS / ADJUSTMENT NOTES ----------
        b.Entity<Invoice>(e =>
        {
            e.HasIndex(i => i.InvoiceNo).IsUnique();
            e.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            e.ToTable(t => t.HasCheckConstraint("CK_Invoice_Amount", "[Amount] >= 0"));
            e.HasOne(i => i.Registration).WithMany(r => r.Invoices)
             .HasForeignKey(i => i.RegistrationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.User).WithMany()
             .HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Payment>(e =>
        {
            e.HasIndex(p => p.ReceiptNo).IsUnique();
            e.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(p => p.Invoice).WithMany(i => i.Payments)
             .HasForeignKey(p => p.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<AdjustmentNote>(e =>
        {
            e.HasIndex(n => n.NoteNo).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Adjustment_Amount", "[Amount] >= 0"));
            e.HasOne(n => n.Invoice).WithMany(i => i.AdjustmentNotes)
             .HasForeignKey(n => n.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- NOTIFICATIONS ----------
        b.Entity<Notification>(e =>
        {
            e.Property(n => n.Channel).HasConversion<string>().HasMaxLength(10);
            e.HasOne(n => n.User).WithMany(u => u.Notifications)
             .HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(n => n.Event).WithMany()
             .HasForeignKey(n => n.EventId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
