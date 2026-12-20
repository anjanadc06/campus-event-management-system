using CampusEvents.Models;
using Microsoft.AspNetCore.Identity;

namespace CampusEvents.Data;

/// <summary>
/// Fills an empty database with demo accounts, categories, events,
/// registrations and feedback so every screen has data for the demo.
/// Runs only once (when the Users table is empty).
/// </summary>
public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any()) return;

        var hasher = new PasswordHasher<User>();
        User MakeUser(string name, string email, string pwd, UserRole role, string no, string dept, string phone)
        {
            var u = new User
            {
                FullName = name, Email = email, Role = role, MatricOrStaffNo = no,
                Department = dept, ContactNumber = phone, CreatedAt = DateTime.Now.AddDays(-60)
            };
            u.PasswordHash = hasher.HashPassword(u, pwd);
            return u;
        }

        // ---------------- Users ----------------
        var admin = MakeUser("System Administrator", "admin@campus.edu.my", "Admin@123", UserRole.Admin, "ADM001", "Student Affairs Division", "+60123456789");
        var siti  = MakeUser("Dr. Siti Aminah", "siti@campus.edu.my", "Staff@123", UserRole.Staff, "STF1021", "Faculty of Computing", "+60121112222");
        var lim   = MakeUser("Mr. Lim Wei Jie", "lim@campus.edu.my", "Staff@123", UserRole.Staff, "STF2045", "Sports & Recreation Unit", "+60123334444");
        var students = new List<User>
        {
            MakeUser("Ahmad Faiz bin Rahman", "ahmad@student.campus.edu.my", "Student@123", UserRole.Student, "TP060001", "Faculty of Computing", "+60111234567"),
            MakeUser("Nur Aisyah binti Hassan", "aisyah@student.campus.edu.my", "Student@123", UserRole.Student, "TP060002", "Faculty of Business", "+60112345678"),
            MakeUser("Tan Mei Ling", "meiling@student.campus.edu.my", "Student@123", UserRole.Student, "TP060003", "Faculty of Engineering", "+60113456789"),
            MakeUser("Priya Ramasamy", "priya@student.campus.edu.my", "Student@123", UserRole.Student, "TP060004", "Faculty of Computing", "+60114567890"),
            MakeUser("Daniel Wong", "daniel@student.campus.edu.my", "Student@123", UserRole.Student, "TP060005", "Faculty of Design", "+60115678901"),
            MakeUser("Muhammad Hafiz", "hafiz@student.campus.edu.my", "Student@123", UserRole.Student, "TP060006", "Faculty of Engineering", "+60116789012"),
        };
        db.Users.AddRange(admin, siti, lim);
        db.Users.AddRange(students);

        // ---------------- Categories ----------------
        var seminar  = new Category { Name = "Seminar",       Description = "Talks, guest lectures and seminars", ColorHex = "#2563eb", Icon = "bi-mic" };
        var workshop = new Category { Name = "Workshop",      Description = "Hands-on skill building sessions",   ColorHex = "#7c3aed", Icon = "bi-tools" };
        var sports   = new Category { Name = "Sports",        Description = "Tournaments, runs and fitness events", ColorHex = "#16a34a", Icon = "bi-trophy" };
        var club     = new Category { Name = "Club Activity", Description = "Student club and society activities", ColorHex = "#ea580c", Icon = "bi-people" };
        var career   = new Category { Name = "Career",        Description = "Career fairs, resume clinics, industry talks", ColorHex = "#0891b2", Icon = "bi-briefcase" };
        db.Categories.AddRange(seminar, workshop, sports, club, career);
        db.SaveChanges();

        // ---------------- Events ----------------
        var today = DateTime.Today;
        Event Ev(string title, string desc, Category c, User org, string venue, int dayOffset, int hour, int hours, int cap)
            => new Event
            {
                Title = title, Description = desc, CategoryId = c.Id, OrganizerId = org.Id, Venue = venue,
                StartDateTime = today.AddDays(dayOffset).AddHours(hour),
                EndDateTime = today.AddDays(dayOffset).AddHours(hour + hours),
                RegistrationDeadline = today.AddDays(dayOffset - 1).AddHours(23).AddMinutes(59),
                Capacity = cap, CreatedAt = today.AddDays(Math.Min(dayOffset, 0) - 14)
            };

        var e1 = Ev("AI in Education Seminar", "A seminar on how generative AI is changing teaching and learning in Malaysian universities. Includes a panel discussion with industry speakers and a Q&A session.", seminar, siti, "Main Auditorium, Block A", -20, 9, 3, 100);
        var e2 = Ev("Inter-Faculty Futsal Tournament", "Annual futsal tournament between faculties. Teams of 5 + 2 reserves. Jerseys provided by the Sports Unit.", sports, lim, "Indoor Sports Complex", -10, 14, 5, 40);
        var e3 = Ev("Python for Data Analytics Workshop", "Learn pandas, matplotlib and basic data cleaning in a 4-hour hands-on lab. Bring your own laptop with Python 3.10+ installed.", workshop, siti, "Computer Lab 3, Block C", -5, 10, 4, 30);
        var e4 = Ev("Cybersecurity Awareness Talk", "Learn how phishing, social engineering and weak passwords put students at risk, and how to protect your accounts.", seminar, siti, "Lecture Theatre 2", 3, 10, 2, 120);
        var e5 = Ev("Hands-on ASP.NET Core Workshop", "Build a Razor Pages web application connected to SQL Server in one afternoon. Limited seats - waitlist available.", workshop, siti, "Computer Lab 1, Block C", 7, 14, 3, 3);
        var e6 = Ev("Campus Fun Run 2026", "5 km fun run around the campus lake. Free event T-shirt and medal for all finishers. Please state your T-shirt size in the remarks.", sports, lim, "Campus Lake Starting Point", 12, 7, 3, 300);
        var e7 = Ev("Photography Club Night Walk", "An evening photo walk around the city centre led by senior club members. Beginners are welcome; phone cameras are fine.", club, lim, "Meet at Main Gate", 5, 19, 3, 25);
        var e8 = Ev("Resume Clinic & Mock Interviews", "Get your resume reviewed by HR professionals and practise interviews before the career fair.", career, siti, "Career Centre, Level 2", 15, 9, 6, 50);
        var e9 = Ev("Debate Club Open Trials", "Trials for the university debate team. Motions will be released 30 minutes before each round.", club, lim, "Seminar Room 4", 20, 15, 3, 30);
        var e10 = Ev("Robotics Club Showcase", "Showcase of student-built robots and drones.", club, siti, "Exhibition Hall", 9, 10, 4, 80);
        var e11 = Ev("Advanced Data Analytics with Python", "Follow-up to the Python for Data Analytics Workshop: machine-learning basics with scikit-learn. PREREQUISITE: you must have attended the introductory workshop.", workshop, siti, "Computer Lab 3, Block C", 18, 10, 4, 25);
        var e12 = Ev("Engineering Design Thinking Bootcamp", "A one-day bootcamp on design thinking for engineering projects. Open to Faculty of Engineering students only.", workshop, lim, "Engineering Studio, Block E", 10, 9, 7, 30);

        // Fees (RM) - paid events go through the payment gateway
        e3.Fee = 10; e6.Fee = 25; e8.Fee = 15; e12.Fee = 20;
        // Speakers / facilitators (evaluated in the feedback form)
        e1.SpeakerName = "Prof. Dr. Rahim Osman"; e3.SpeakerName = "Dr. Siti Aminah"; e4.SpeakerName = "Ms. Kavitha Nair (CyberSecurity Malaysia)";
        e5.SpeakerName = "Dr. Siti Aminah"; e8.SpeakerName = "HR Team, TechCorp Sdn Bhd"; e11.SpeakerName = "Dr. Siti Aminah"; e12.SpeakerName = "Ir. Ong Kah Seng";
        // Eligibility
        e12.EligibleDepartment = "Faculty of Engineering";

        e10.Status = EventStatus.Cancelled;
        e10.CancellationReason = "Exhibition Hall is closed for maintenance. The showcase will be rescheduled next semester.";

        db.Events.AddRange(e1, e2, e3, e4, e5, e6, e7, e8, e9, e10, e11, e12);
        db.SaveChanges();
        e11.PrerequisiteEventId = e3.Id;   // must have attended e3 first
        db.SaveChanges();

        // ---------------- Registrations + logs ----------------
        int invNo = 0, payNo = 0, noteNo = 0;
        void Reg(Event ev, User u, RegistrationStatus st, string? remarks = null, int minutesOffset = 0)
        {
            var at = ev.CreatedAt.AddDays(2).AddMinutes(minutesOffset);
            var r = new Registration { EventId = ev.Id, UserId = u.Id, Status = st, Remarks = remarks, RegisteredAt = at };
            r.Logs.Add(new RegistrationLog
            {
                Action = st == RegistrationStatus.Waitlisted ? "Waitlisted" : "Registered",
                Details = $"Registered for '{ev.Title}'", PerformedByUserId = u.Id, Timestamp = at
            });
            if (st == RegistrationStatus.Attended)
                r.Logs.Add(new RegistrationLog { Action = "Attended", Details = "Attendance marked by organizer", PerformedByUserId = ev.OrganizerId, Timestamp = ev.EndDateTime });
            if (st == RegistrationStatus.Cancelled)
                r.Logs.Add(new RegistrationLog { Action = "Cancelled", Details = "Cancelled by user", PerformedByUserId = u.Id, Timestamp = at.AddDays(1) });

            // Paid events -> invoice (+ payment / credit note)
            if (ev.Fee > 0 && st != RegistrationStatus.Waitlisted)
            {
                invNo++;
                var inv = new Invoice
                {
                    InvoiceNo = $"INV-{at:yyyy}-{invNo:D5}", UserId = u.Id, Amount = ev.Fee, IssuedAt = at,
                    DueDate = at.AddDays(3), Status = InvoiceStatus.Paid
                };
                if (st == RegistrationStatus.PendingPayment) inv.Status = InvoiceStatus.Unpaid;
                else
                {
                    payNo++;
                    inv.Payments.Add(new Payment
                    {
                        ReceiptNo = $"RCP-{at:yyyy}-{payNo:D5}", TransactionRef = $"TXN{at:yyyyMMddHHmm}{payNo:D3}",
                        Amount = ev.Fee, Method = payNo % 2 == 0 ? "FPX Online Banking" : "Card",
                        CardLast4 = payNo % 2 == 0 ? null : "4242", Status = PaymentStatus.Success,
                        GatewayMessage = "Approved (sandbox)", PaidAt = at.AddMinutes(3)
                    });
                    r.Logs.Add(new RegistrationLog { Action = "Paid", Details = $"Payment of RM {ev.Fee:0.00} received", PerformedByUserId = u.Id, Timestamp = at.AddMinutes(3) });
                }
                if (st == RegistrationStatus.Cancelled)
                {
                    inv.Status = InvoiceStatus.Refunded;
                    noteNo++;
                    inv.AdjustmentNotes.Add(new AdjustmentNote
                    {
                        NoteNo = $"CN-{at:yyyy}-{noteNo:D5}", NoteType = "Credit", Amount = ev.Fee,
                        Reason = "Refund for cancelled registration", CreatedAt = at.AddDays(1)
                    });
                }
                r.Invoices.Add(inv);
            }
            db.Registrations.Add(r);
        }

        // Past events: mix of attended / no-show / cancelled
        for (int i = 0; i < students.Count; i++)
            Reg(e1, students[i], i < 5 ? RegistrationStatus.Attended : RegistrationStatus.Registered, null, i);
        Reg(e1, lim, RegistrationStatus.Attended, null, 10);
        for (int i = 0; i < 4; i++)
            Reg(e2, students[i], RegistrationStatus.Attended, null, i);
        Reg(e2, students[5], RegistrationStatus.Cancelled, null, 9);
        for (int i = 1; i < students.Count; i++)
            Reg(e3, students[i], i == 2 ? RegistrationStatus.Registered : RegistrationStatus.Attended, null, i);

        // Upcoming events
        Reg(e4, students[0], RegistrationStatus.Registered, null, 1);
        Reg(e4, students[1], RegistrationStatus.Registered, null, 2);
        Reg(e4, students[3], RegistrationStatus.Registered, null, 3);
        Reg(e5, students[1], RegistrationStatus.Registered, "Will bring my own laptop", 1);
        Reg(e5, students[2], RegistrationStatus.Registered, null, 2);
        Reg(e5, students[3], RegistrationStatus.Registered, null, 3);
        Reg(e5, students[4], RegistrationStatus.Waitlisted, null, 4);   // event full -> waitlist
        Reg(e6, students[0], RegistrationStatus.Registered, "T-shirt size: L", 1);
        Reg(e6, students[2], RegistrationStatus.Registered, "T-shirt size: S", 2);
        Reg(e6, students[5], RegistrationStatus.Registered, "T-shirt size: M", 3);
        Reg(e7, students[4], RegistrationStatus.Registered, null, 1);
        Reg(e8, students[0], RegistrationStatus.Registered, null, 1);
        Reg(e8, students[3], RegistrationStatus.Registered, null, 2);
        Reg(e8, students[5], RegistrationStatus.PendingPayment, null, 3);   // invoice not paid yet
        Reg(e6, students[4], RegistrationStatus.Cancelled, "T-shirt size: XL", 4); // refunded -> credit note
        Reg(e11, students[3], RegistrationStatus.Registered, null, 1);        // Priya attended e3 (prerequisite met)
        Reg(e12, students[2], RegistrationStatus.Registered, null, 1);        // Engineering student
        db.SaveChanges();

        // ---------------- Feedback for past events ----------------
        var comments = new[]
        {
            "Very informative, the speakers were excellent.",
            "Good event but the venue was a bit crowded.",
            "Loved it! Please organise more sessions like this.",
            "Content was useful, but it started 15 minutes late.",
            "Great hands-on practice and helpful facilitators."
        };
        void Fb(Event ev, User u, int o, int c, int org, int v, bool rec, int ci)
            => db.Feedbacks.Add(new Feedback
            {
                EventId = ev.Id, UserId = u.Id, OverallRating = o, ContentRating = c, SpeakerRating = Math.Min(5, c + (ci % 2)), OrganizationRating = org,
                VenueRating = v, WouldRecommend = rec, Comments = comments[ci], SubmittedAt = ev.EndDateTime.AddHours(5)
            });
        Fb(e1, students[0], 5, 5, 4, 4, true, 0);
        Fb(e1, students[1], 4, 4, 4, 3, true, 1);
        Fb(e1, students[2], 5, 5, 5, 4, true, 2);
        Fb(e2, students[0], 4, 4, 3, 5, true, 3);
        Fb(e2, students[1], 5, 4, 5, 5, true, 2);
        Fb(e3, students[1], 5, 5, 5, 4, true, 4);
        Fb(e3, students[3], 3, 4, 3, 3, false, 3);

        // ---------------- Sample enquiry ----------------
        db.Enquiries.Add(new Enquiry
        {
            EventId = e5.Id, UserId = students[0].Id, Subject = "Do I need Visual Studio installed?",
            Message = "Hi, may I know whether Visual Studio or VS Code is required for the workshop?",
            CreatedAt = DateTime.Now.AddDays(-1)
        });
        db.Enquiries.Add(new Enquiry
        {
            EventId = e6.Id, UserId = students[2].Id, Subject = "Water stations",
            Message = "Will there be water stations along the route?",
            Reply = "Yes, there will be two water stations at the 2 km and 4 km marks.",
            Status = EnquiryStatus.Answered, CreatedAt = DateTime.Now.AddDays(-3), RepliedAt = DateTime.Now.AddDays(-2)
        });

        db.Enquiries.Add(new Enquiry
        {
            EventId = null, UserId = students[1].Id, Subject = "Booking a hall for a club event",
            Message = "Hi, how can our club request to organise an event on the system?",
            CreatedAt = DateTime.Now.AddHours(-5)
        });

        // ---------------- Welcome notifications ----------------
        foreach (var s in students)
            db.Notifications.Add(new Notification
            {
                UserId = s.Id, Title = "Welcome to Campus Events",
                Message = "Browse upcoming seminars, workshops, sports and club activities and register online."
            });

        db.SaveChanges();
    }
}
