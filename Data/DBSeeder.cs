using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Unimart.Models;
using Unimart.Models.Enums;

namespace Unimart.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(UnimartDbContext context)
    {
        await context.Database.MigrateAsync();

        var hasher = new PasswordHasher<User>();
        var rng = new Random(2026); // Deterministic seed for consistent data

        var schools = new[]
        {
            "School of Information and Technology",
            "School of Accountancy",
            "School of Education",
            "School of Business Hospitality and Tourism Management",
            "School of Engineering",
            "School of Arts and Sciences",
            "School of Architecture and Fine Arts"
        };

        // =========================================================================
        // 1. SEED USERS (55 Users: 2 SystemAdmins, 3 BookstoreAdmins, 50 Students)
        // =========================================================================
        if (await context.Users.CountAsync() < 50)
        {
            var usersToAdd = new List<User>();

            // Core Easy-to-Login Demo Accounts
            var coreUsers = new List<(string Name, string Email, UserRole Role, string Password)>
            {
                ("DWCC System Admin", "admin@dwcc.edu.ph", UserRole.SystemAdmin, "Admin@123"),
                ("IT Governance Officer", "sysadmin2@dwcc.edu.ph", UserRole.SystemAdmin, "Admin@123"),
                ("DWCC Bookstore Staff", "bookstore@dwcc.edu.ph", UserRole.BookstoreAdmin, "Store@123"),
                ("Bookstore Counter 2", "bookstore2@dwcc.edu.ph", UserRole.BookstoreAdmin, "Store@123"),
                ("Bookstore Inventory Clerk", "bookstore3@dwcc.edu.ph", UserRole.BookstoreAdmin, "Store@123"),
                ("Juan Dela Cruz", "juan.delacruz@dwcc.edu.ph", UserRole.Student, "Student@123"),
                ("Maria Clara Santos", "maria.santos@dwcc.edu.ph", UserRole.Student, "Student@123")
            };

            foreach (var cu in coreUsers)
            {
                if (!await context.Users.AnyAsync(u => u.DwccEmail == cu.Email))
                {
                    var user = new User
                    {
                        FullName = cu.Name,
                        DwccEmail = cu.Email,
                        Role = cu.Role,
                        IsEmailVerified = true,
                        CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(30, 120))
                    };
                    user.PasswordHash = hasher.HashPassword(user, cu.Password);
                    usersToAdd.Add(user);
                }
            }

            string[] firstNames =
            {
                "Gabriel", "Angela", "Mark", "Sofia", "Joshua", "Camille", "Christian", "Bea",
                "John Paul", "Andrea", "Rafael", "Jasmine", "Daniel", "Katrina", "Miguel", "Nicole",
                "Carlo", "Patricia", "Kenneth", "Alyssa", "Angelo", "Bianca", "Jerome", "Claire",
                "Vincent", "Hannah", "Adrian", "Kyla", "Patrick", "Mikaela", "Neil", "Trisha",
                "Francis", "Denise", "Lawrence", "Samantha", "Kevin", "Pauline", "Raymond", "Erika",
                "Bryan", "Rica", "Dominic", "Shaina", "ivan", "Clarisse", "Aldrin", "Mae"
            };

            string[] lastNames =
            {
                "Reyes", "Garcia", "Mendoza", "Torres", "Flores", "Ramos", "Gonzales", "Bautista",
                "Villanueva", "Fernandez", "Cruz", "De Guzman", "Perez", "Castillo", "Rivera", "Aquino",
                "Navarro", "Salazar", "Mercado", "Morales", "Diaz", "Santiago", "Pascual", "Valdez"
            };

            // Generate 48 more students (Total = 55 users)
            for (int i = 0; i < 48; i++)
            {
                string fName = firstNames[i % firstNames.Length];
                string lName = lastNames[(i * 3) % lastNames.Length];
                string fullName = $"{char.ToUpper(fName[0])}{fName[1..]} {lName}";
                string email = $"{fName.ToLower().Replace(" ", "")}.{lName.ToLower()}{i + 1}@dwcc.edu.ph";

                if (!await context.Users.AnyAsync(u => u.DwccEmail == email))
                {
                    var student = new User
                    {
                        FullName = fullName,
                        DwccEmail = email,
                        Role = UserRole.Student,
                        IsEmailVerified = true,
                        CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(1, 90))
                    };
                    student.PasswordHash = hasher.HashPassword(student, "Student@123");
                    usersToAdd.Add(student);
                }
            }

            if (usersToAdd.Any())
            {
                context.Users.AddRange(usersToAdd);
                await context.SaveChangesAsync();
            }
        }

        // =========================================================================
        // 2. SEED ACADEMIC CATEGORIES (56 Subjects across all 7 DWCC Schools)
        // =========================================================================
        if (await context.AcademicCategories.CountAsync() < 50)
        {
            var categoryTemplates = new List<(string Dept, string Code, string Title)>
            {
                // School of Information and Technology (8)
                ("School of Information and Technology", "IT 101", "Introduction to Computing"),
                ("School of Information and Technology", "IT 102", "Computer Programming 1 (C++)"),
                ("School of Information and Technology", "IT 201", "Data Structures and Algorithms"),
                ("School of Information and Technology", "IT 202", "Object-Oriented Programming 2"),
                ("School of Information and Technology", "IT 301", "Database Management Systems"),
                ("School of Information and Technology", "IT 302", "Web Systems and Technologies"),
                ("School of Information and Technology", "IT 305", "Networking and Data Communications"),
                ("School of Information and Technology", "IT 401", "Capstone Project and Research 1"),

                // School of Accountancy (8)
                ("School of Accountancy", "ACC 101", "Financial Accounting and Reporting"),
                ("School of Accountancy", "ACC 102", "Conceptual Framework and Accounting Standards"),
                ("School of Accountancy", "ACC 201", "Intermediate Accounting 1"),
                ("School of Accountancy", "ACC 202", "Intermediate Accounting 2"),
                ("School of Accountancy", "ACC 205", "Cost Accounting and Control"),
                ("School of Accountancy", "TAX 201", "Income Taxation"),
                ("School of Accountancy", "LAW 201", "Obligations and Contracts"),
                ("School of Accountancy", "AUD 301", "Auditing and Assurance Principles"),

                // School of Education (8)
                ("School of Education", "EDUC 101", "The Child and Adolescent Learners"),
                ("School of Education", "EDUC 102", "Facilitating Learner-Centered Teaching"),
                ("School of Education", "EDUC 103", "The Teaching Profession"),
                ("School of Education", "EDUC 201", "Technology for Teaching and Learning 1"),
                ("School of Education", "EDUC 205", "Assessment in Learning 1"),
                ("School of Education", "EDUC 206", "Assessment in Learning 2"),
                ("School of Education", "EDUC 301", "The Teacher and the School Curriculum"),
                ("School of Education", "EDUC 401", "Field Study and Practice Teaching"),

                // School of Business Hospitality and Tourism Management (8)
                ("School of Business Hospitality and Tourism Management", "BHTM 101", "Macro Perspective of Tourism and Hospitality"),
                ("School of Business Hospitality and Tourism Management", "BHTM 102", "Risk Management as Applied to Safety & Sanitation"),
                ("School of Business Hospitality and Tourism Management", "BHTM 201", "Kitchen Essentials and Basic Food Preparation"),
                ("School of Business Hospitality and Tourism Management", "BHTM 204", "Front Office Operations and Management"),
                ("School of Business Hospitality and Tourism Management", "BHTM 301", "Tour and Travel Management"),
                ("School of Business Hospitality and Tourism Management", "MGT 101", "Principles of Management and Organization"),
                ("School of Business Hospitality and Tourism Management", "MGT 201", "Operations Management and TQM"),
                ("School of Business Hospitality and Tourism Management", "MKT 201", "Marketing Management"),

                // School of Engineering (8)
                ("School of Engineering", "MATH 103", "Differential Calculus"),
                ("School of Engineering", "MATH 104", "Integral Calculus"),
                ("School of Engineering", "PHYS 102", "Physics for Engineers"),
                ("School of Engineering", "CE 201", "Computer-Aided Drafting (CAD)"),
                ("School of Engineering", "CE 204", "Engineering Mechanics"),
                ("School of Engineering", "CE 205", "Strength of Materials"),
                ("School of Engineering", "CE 301", "Surveying and Geomatics"),
                ("School of Engineering", "EE 201", "Basic Electrical Engineering"),

                // School of Arts and Sciences (8)
                ("School of Arts and Sciences", "PE 101", "Physical Fitness and Wellness"),
                ("School of Arts and Sciences", "PE 102", "Rhythmic Activities and Folk Dance"),
                ("School of Arts and Sciences", "BIO 101", "General Botany and Laboratory"),
                ("School of Arts and Sciences", "BIO 102", "General Zoology and Laboratory"),
                ("School of Arts and Sciences", "CHEM 101", "General Inorganic Chemistry"),
                ("School of Arts and Sciences", "PSYC 101", "Understanding the Self"),
                ("School of Arts and Sciences", "COMM 101", "Purposive Communication"),
                ("School of Arts and Sciences", "SOC 101", "The Contemporary World"),

                // School of Architecture and Fine Arts (8)
                ("School of Architecture and Fine Arts", "ARCH 101", "Architectural Design 1"),
                ("School of Architecture and Fine Arts", "ARCH 102", "Architectural Graphics and Drafting"),
                ("School of Architecture and Fine Arts", "ARCH 201", "History of Architecture 1"),
                ("School of Architecture and Fine Arts", "ARCH 204", "Building Technology 1"),
                ("School of Architecture and Fine Arts", "ARCH 301", "Architectural Interiors"),
                ("School of Architecture and Fine Arts", "FA 101", "Freehand Drawing and Sketching"),
                ("School of Architecture and Fine Arts", "FA 201", "Color Theory and Studio Practice"),
                ("School of Architecture and Fine Arts", "FA 301", "Digital Illustration and Rendering")
            };

            var categoriesToAdd = new List<AcademicCategory>();
            foreach (var c in categoryTemplates)
            {
                if (!await context.AcademicCategories.AnyAsync(x => x.SubjectCode == c.Code && x.Department == c.Dept))
                {
                    categoriesToAdd.Add(new AcademicCategory
                    {
                        Department = c.Dept,
                        SubjectCode = c.Code,
                        SubjectTitle = c.Title,
                        IsActive = true
                    });
                }
            }

            if (categoriesToAdd.Any())
            {
                context.AcademicCategories.AddRange(categoriesToAdd);
                await context.SaveChangesAsync();
            }
        }

        // =========================================================================
        // 3. SEED ACADEMIC ITEMS (60 Items: 15 Bookstore Items + 45 Peer Listings)
        // =========================================================================
        if (await context.AcademicItems.CountAsync() < 50)
        {
            var bookstoreAdmins = await context.Users
                .Where(u => u.Role == UserRole.BookstoreAdmin)
                .ToListAsync();

            var students = await context.Users
                .Where(u => u.Role == UserRole.Student)
                .ToListAsync();

            var categories = await context.AcademicCategories.ToListAsync();

            var itemsToAdd = new List<AcademicItem>();

            // 15 Official DWCC Bookstore Items
            var storeCatalog = new List<(string Title, string Desc, string Code, string Dept, decimal Price, int Qty)>
            {
                ("DWCC Official PE Uniform Set (Small)", "Official DWCC PE shirt and jogging pants. Claim at Bookstore Ground Floor.", "PE 101", "School of Arts and Sciences", 650m, 22),
                ("DWCC Official PE Uniform Set (Medium)", "Official DWCC PE shirt and jogging pants. Claim at Bookstore Ground Floor.", "PE 101", "School of Arts and Sciences", 650m, 30),
                ("DWCC Official PE Uniform Set (Large)", "Official DWCC PE shirt and jogging pants. Claim at Bookstore Ground Floor.", "PE 101", "School of Arts and Sciences", 650m, 18),
                ("DWCC Science Laboratory Coat (Medium)", "Embroidered white laboratory gown for Chemistry and Biology classes.", "CHEM 101", "School of Arts and Sciences", 520m, 15),
                ("DWCC Science Laboratory Coat (Large)", "Embroidered white laboratory gown for Chemistry and Zoology classes.", "BIO 102", "School of Arts and Sciences", 520m, 4),
                ("OOP 2 & C# Laboratory Manual (2026 Edition)", "Printed official lab manual for IT 202 Object-Oriented Programming 2.", "IT 202", "School of Information and Technology", 280m, 3),
                ("Database Systems Workbook & SQL Lab Guide", "Official printed lab workbook for IT 301.", "IT 301", "School of Information and Technology", 260m, 16),
                ("DWCC Culinary & Hospitality Chef Apron Set", "White chef apron, neckerchief, and hairnet for BHTM kitchen laboratory.", "BHTM 201", "School of Business Hospitality and Tourism Management", 420m, 20),
                ("Financial Accounting Practice Set & Ledger", "Official columnar pad and practice set for ACC 101.", "ACC 101", "School of Accountancy", 195m, 35),
                ("DWCC Engineering Drawing Plate Pad (A3)", "Pre-bordered 50-sheet A3 drafting pad with DWCC title block.", "CE 201", "School of Engineering", 240m, 12),
                ("Architectural Tracing Paper Roll (24-inch)", "High-transparency vellum roll for ARCH 102 drafting plates.", "ARCH 102", "School of Architecture and Fine Arts", 310m, 5),
                ("DWCC Official NSTP / CWTS Polo Shirt (Medium)", "Official institutional shirt for weekend community immersion.", "SOC 101", "School of Arts and Sciences", 380m, 28),
                ("Assessment in Learning Activity Manual", "Printed module and rubric workbook for EDUC 205.", "EDUC 205", "School of Education", 230m, 19),
                ("DWCC ID Lace & Card Holder Set", "Official botanical green DWCC lanyard with rigid PVC ID protector.", "IT 101", "School of Information and Technology", 95m, 50),
                ("Income Taxation Reviewer & Tax Tables Booklet", "Updated 2026 TRAIN Law reference booklet for TAX 201.", "TAX 201", "School of Accountancy", 210m, 2)
            };

            for (int i = 0; i < storeCatalog.Count; i++)
            {
                var sc = storeCatalog[i];
                var owner = bookstoreAdmins[i % bookstoreAdmins.Count];
                itemsToAdd.Add(new AcademicItem
                {
                    Title = sc.Title,
                    Description = sc.Desc,
                    SubjectCode = sc.Code,
                    Department = sc.Dept,
                    TransactionType = TransactionType.Sale,
                    Condition = ItemCondition.BrandNew,
                    Price = sc.Price,
                    Quantity = sc.Qty,
                    IsInstitutionalStoreItem = true,
                    IsAvailable = sc.Qty > 0,
                    OwnerId = owner.Id,
                    CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(5, 45))
                });
            }

            // 45 Peer-to-Peer Student Listings (Sale, Rent, Donation)
            string[] peerItemNames =
            {
                "C# 12 and .NET Core Programming Textbook",
                "Casio fx-991EX ClassWiz Scientific Calculator",
                "Rotring T-Square (24-inch) & Triangular Scale",
                "Financial Accounting & Reporting Reviewer Notes",
                "Facilitating Learner-Centered Teaching Book",
                "Differential & Integral Calculus (Leithold)",
                "Arduino Uno R3 Starter Kit with Breadboard",
                "Prismacolor Premier 36 Colored Pencils Set",
                "Intermediate Accounting Vol. 1 (Valix)",
                "Engineering Mechanics: Statics & Dynamics",
                "Hospitality & Tourism Front Office Manual",
                "General Zoology Dissecting Kit (Complete)",
                "Architectural Drafting Table Portable Board",
                "Obligations and Contracts (De Leon) Textbook",
                "Purposive Communication Printed Module & Notes"
            };

            string[] meetupSpots =
            {
                "DWCC Main Library Lobby",
                "DWCC Canteen Ground Floor",
                "Main Gate Student Bench",
                "Engineering Building Corridor",
                "IT Computer Lab Hallway",
                "Architecture Drafting Studio Entrance"
            };

            var txTypes = new[] { TransactionType.Sale, TransactionType.Rent, TransactionType.Donation };
            var conditions = new[] { ItemCondition.LikeNew, ItemCondition.Good, ItemCondition.Fair };

            for (int i = 0; i < 45; i++)
            {
                var cat = categories[i % categories.Count];
                var seller = students[i % students.Count];
                var txType = txTypes[i % txTypes.Length];
                var cond = conditions[i % conditions.Length];
                string baseTitle = peerItemNames[i % peerItemNames.Length];
                string spot = meetupSpots[i % meetupSpots.Length];

                decimal price = txType switch
                {
                    TransactionType.Donation => 0.00m,
                    TransactionType.Rent => rng.Next(80, 250),
                    _ => rng.Next(150, 750)
                };

                string actionLabel = txType switch
                {
                    TransactionType.Donation => "Free donation for fellow DWCC students.",
                    TransactionType.Rent => "Available for semester or exam-week rental.",
                    _ => "Pre-loved academic item in reliable condition."
                };

                itemsToAdd.Add(new AcademicItem
                {
                    Title = $"{baseTitle} (#{i + 1})",
                    Description = $"{actionLabel} Well-maintained for {cat.SubjectCode} ({cat.SubjectTitle}). Preferred campus meetup: {spot}.",
                    SubjectCode = cat.SubjectCode,
                    Department = cat.Department,
                    TransactionType = txType,
                    Condition = cond,
                    Price = price,
                    Quantity = rng.Next(1, 4),
                    IsInstitutionalStoreItem = false,
                    IsAvailable = true,
                    OwnerId = seller.Id,
                    CreatedAt = DateTime.UtcNow.AddHours(-rng.Next(2, 600))
                });
            }

            context.AcademicItems.AddRange(itemsToAdd);
            await context.SaveChangesAsync();
        }

        // =========================================================================
        // 4. SEED RESERVATIONS (55 Reservations with Unique 8-Char Claim Stubs)
        // =========================================================================
        if (await context.Reservations.CountAsync() < 50)
        {
            var allItems = await context.AcademicItems.ToListAsync();
            var students = await context.Users
                .Where(u => u.Role == UserRole.Student)
                .ToListAsync();

            var statuses = new[]
            {
                ReservationStatus.Pending,
                ReservationStatus.Confirmed,
                ReservationStatus.Completed,
                ReservationStatus.Cancelled,
                ReservationStatus.Declined
            };

            var reservationsToAdd = new List<Reservation>();
            var usedCodes = new HashSet<string>(
                await context.Reservations.Select(r => r.ClaimStubCode).ToListAsync()
            );

            for (int i = 0; i < 55; i++)
            {
                var item = allItems[i % allItems.Count];
                // Ensure requester is not the item owner
                var requester = students[(i + 3) % students.Count];
                if (requester.Id == item.OwnerId)
                {
                    requester = students[(i + 4) % students.Count];
                }

                string stubCode;
                do
                {
                    stubCode = $"DWCC{rng.Next(1000, 9999)}";
                } while (!usedCodes.Add(stubCode));

                var status = statuses[i % statuses.Length];
                var reservedAt = DateTime.UtcNow.AddHours(-rng.Next(1, 240));

                reservationsToAdd.Add(new Reservation
                {
                    ClaimStubCode = stubCode,
                    ItemId = item.Id,
                    RequesterId = requester.Id,
                    QuantityReserved = 1,
                    Status = status,
                    ReservedAt = reservedAt,
                    ClaimedAt = status == ReservationStatus.Completed
                        ? reservedAt.AddHours(rng.Next(1, 24))
                        : null
                });
            }

            context.Reservations.AddRange(reservationsToAdd);
            await context.SaveChangesAsync();
        }

        // =========================================================================
        // 5. SEED CAMPUS MEETUP MESSAGES (110 Messages across Peer Reservations)
        // =========================================================================
        if (await context.Messages.CountAsync() < 50)
        {
            var peerReservations = await context.Reservations
                .Include(r => r.Item)
                .Where(r => r.Item != null && !r.Item.IsInstitutionalStoreItem)
                .Take(40)
                .ToListAsync();

            string[] buyerOpeners =
            {
                "Hi! Is this item still available for pickup today?",
                "Hello! Can we meet at the DWCC Main Library Lobby between classes?",
                "Good day! Just reserved this—what time are you free on campus?",
                "Hi! Does this include the complete set/notes mentioned in the post?",
                "Hello! Can we do the handover near the DWCC Canteen at 1:30 PM?"
            };

            string[] sellerReplies =
            {
                "Yes, still available! 1:30 PM at the Library Lobby works for me.",
                "Hi! Confirmed your reservation. Just show me your claim stub code when we meet.",
                "Good day! Yes, everything is complete and ready. See you on campus!",
                "Sure! I have a vacant period at 3:00 PM near the Main Gate bench.",
                "Got it! Message me here once you're near the building."
            };

            string[] followUps =
            {
                "On my way now! Wearing a green DWCC lanyard.",
                "Copy that, see you in 5 minutes!"
            };

            var messagesToAdd = new List<Message>();

            for (int i = 0; i < peerReservations.Count; i++)
            {
                var res = peerReservations[i];
                int buyerId = res.RequesterId;
                int sellerId = res.Item!.OwnerId;

                messagesToAdd.Add(new Message
                {
                    ReservationId = res.Id,
                    SenderId = buyerId,
                    Content = buyerOpeners[i % buyerOpeners.Length],
                    SentAt = res.ReservedAt.AddMinutes(5),
                    IsRead = true
                });

                messagesToAdd.Add(new Message
                {
                    ReservationId = res.Id,
                    SenderId = sellerId,
                    Content = sellerReplies[i % sellerReplies.Length],
                    SentAt = res.ReservedAt.AddMinutes(18),
                    IsRead = i % 2 == 0
                });

                if (i < 30)
                {
                    messagesToAdd.Add(new Message
                    {
                        ReservationId = res.Id,
                        SenderId = buyerId,
                        Content = followUps[i % followUps.Length],
                        SentAt = res.ReservedAt.AddMinutes(30),
                        IsRead = false
                    });
                }
            }

            context.Messages.AddRange(messagesToAdd);
            await context.SaveChangesAsync();
        }
    }
}