using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Controllers;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;
using SportCourt.Web.Services.Payments;
using SportCourt.Web.ViewModels;

internal static class SqlChecks
{
    public static async Task RunAsync()
    {
        var connection = Environment.GetEnvironmentVariable("SPORTCOURT_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set SPORTCOURT_TEST_CONNECTION to the local SportCourtManager database.");
        var target = new SqlConnectionStringBuilder(connection);
        if (target.InitialCatalog != "SportCourtManager" || target.DataSource != "127.0.0.1,14333")
            throw new InvalidOperationException("SQL checks only run against local SportCourtManager at 127.0.0.1,14333.");
        var options = new DbContextOptionsBuilder<SportCourtDbContext>().UseSqlServer(connection).Options;
        SportCourtDbContext OpenDb() => new(options);
        var tag = "review-" + Guid.NewGuid().ToString("N");
        var checks = 0;
        void Check(bool value, string name)
        {
            if (!value) throw new InvalidOperationException("FAILED: " + name);
            Console.WriteLine("PASS SQL: " + name);
            checks++;
        }

        var createdCustomerIds = new List<int>();
        AdminCourtsController Admin(SportCourtDbContext db, AdminCourtFormViewModel form)
        {
            var controller = new AdminCourtsController(db);
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new MemoryTempData());
            var errors = new List<ValidationResult>();
            Validator.TryValidateObject(form, new ValidationContext(form), errors, true);
            foreach (var error in errors)
                foreach (var field in error.MemberNames.DefaultIfEmpty(""))
                    controller.ModelState.AddModelError(field, error.ErrorMessage ?? "Invalid");
            return controller;
        }

        try
        {
            await using var setup = OpenDb();
            Check(!(await setup.Database.GetPendingMigrationsAsync()).Any(), "all migrations applied");
            var sports = await setup.Sports.ToDictionaryAsync(x => x.Code);
            var badminton = sports["badminton"].Id;
            var football = sports["football"].Id;
            var number = (await setup.Courts.Where(x => x.SportId == badminton && x.FootballTeamSize == null)
                .MaxAsync(x => (int?)x.CourtNumber) ?? 0) + 1;
            var fixture = new Court { SportId = badminton, CourtNumber = number, Name = $"Sân số {number}",
                Description = tag, HourlyRate = 200000m, CreatedAt = DateTimeOffset.UtcNow };
            setup.Courts.Add(fixture);
            var phone = "09" + Random.Shared.Next(10000000, 99999999);
            while (await setup.Customers.AnyAsync(x => x.Phone == phone))
                phone = "09" + Random.Shared.Next(10000000, 99999999);
            var customer = new Customer { FullName = "Khách kiểm thử", Phone = phone, Notes = tag, CreatedAt = DateTimeOffset.UtcNow };
            setup.Customers.Add(customer);
            await setup.SaveChangesAsync();
            createdCustomerIds.Add(customer.Id);

            async Task<AdminCourtsController> CreateCourt(int sport, int? size, int? n)
            {
                await using var db = OpenDb();
                var form = new AdminCourtFormViewModel { SportId = sport, FootballTeamSize = size,
                    CourtNumber = n, HourlyRate = 200000m, Description = tag };
                var controller = Admin(db, form);
                var result = await controller.Create(form, CancellationToken.None);
                return controller;
            }
            var missing = await CreateCourt(badminton, null, null);
            Check(missing.ModelState[nameof(AdminCourtFormViewModel.CourtNumber)]?.Errors.Count > 0, "missing court number stays a validation error");
            Check(!(await CreateCourt(badminton, null, number)).ModelState.IsValid, "duplicate court number rejected");
            Check(!(await CreateCourt(badminton, null, number + 2)).ModelState.IsValid, "skipped court number rejected");
            Check(!(await CreateCourt(football, null, 1)).ModelState.IsValid, "football court requires team size");
            Check(!(await CreateCourt(football, 6, 1)).ModelState.IsValid, "invalid football size rejected");
            var results = await Task.WhenAll(CreateCourt(badminton, null, number + 1), CreateCourt(badminton, null, number + 1));
            Check(results.Count(x => x.ModelState.IsValid) == 1, "concurrent duplicate court creation has exactly one winner");
            await using (var db = OpenDb())
            {
                var last = await db.Courts.SingleAsync(x => x.Description == tag && x.CourtNumber == number + 1);
                var nextFootball = (await db.Courts.Where(x => x.SportId == football && x.FootballTeamSize == 5)
                    .MaxAsync(x => (int?)x.CourtNumber) ?? 0) + 1;
                var form = new AdminCourtFormViewModel { SportId = football, FootballTeamSize = 5,
                    CourtNumber = nextFootball, HourlyRate = 210000m, Description = tag };
                var controller = Admin(db, form);
                Check(await controller.Edit(last.Id, form, CancellationToken.None) is RedirectToActionResult, "last court can move to another group without gaps");
                await db.Entry(last).ReloadAsync();
                Check(last.Name == $"Sân số {nextFootball}" && last.FootballTeamSize == 5, "editing court keeps stored name and number consistent");
                Check(await db.CourtOpeningHours.CountAsync(x => x.CourtId == last.Id) == 7, "new court receives seven opening-hour rows");
            }
            var day = DateOnly.FromDateTime(BookingService.VietnamNow.DateTime).AddDays(10);
            BookingCreateViewModel Input(int hour, string? selectedPhone = null) => new()
            {
                CourtId = fixture.Id, Date = day, StartHour = hour, EndHour = hour + 1,
                FullName = customer.FullName, Phone = selectedPhone ?? phone, QuotedHourlyRate = fixture.HourlyRate
            };
            async Task<bool> Book(int hour)
            {
                await using var db = OpenDb();
                var controller = new BookingsController(db)
                {
                    ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
                };
                controller.TempData = new TempDataDictionary(controller.HttpContext, new MemoryTempData());
                return await controller.Create(Input(hour), CancellationToken.None) is RedirectToActionResult;
            }
            var races = await Task.WhenAll(Book(10), Book(10));
            Check(races.Count(x => x) == 1, "concurrent requests cannot double-book an hour");
            Check(await Book(11), "adjacent non-overlapping booking succeeds");
            await using (var db = OpenDb())
            {
                db.CourtBlocks.Add(new CourtBlock { CourtId = fixture.Id, StartsAt = BookingService.AtVietnamTime(day, 13),
                    EndsAt = BookingService.AtVietnamTime(day, 14), Reason = tag });
                await db.SaveChangesAsync();
                var result = await new BookingService(db).CreateAsync(Input(13), CancellationToken.None);
                Check(result.Booking is null, "blocked hour rejected at server");
                var changedPrice = Input(14); changedPrice.QuotedHourlyRate = 1;
                Check((await new BookingService(db).CreateAsync(changedPrice, CancellationToken.None)).Booking is null,
                    "stale price cannot create a booking");
                var slots = await new BookingService(db).GetCreateAsync(fixture.Id, day, CancellationToken.None);
                Check(slots!.Slots.Count == 16 && !slots.Slots.Single(x => x.Hour == 10).Available &&
                    !slots.Slots.Single(x => x.Hour == 13).Available, "calendar reflects occupied and blocked hours");
                var lookup = new BookingLookupController(db);
                var model = new BookingLookupViewModel { Phone = phone };
                await lookup.Index(model, CancellationToken.None);
                Check(model.Results.Count == 2 && model.Results.All(x => x.SportName == sports["badminton"].Name),
                    "phone-only lookup returns both orders for the correct customer");
                var other = new BookingLookupViewModel { Phone = "0399999999" };
                // Compare with database rather than assuming this phone has no historical orders.
                var expected = await db.Bookings.CountAsync(b => db.Customers.Any(c => c.Id == b.CustomerId && c.Phone == other.Phone));
                await new BookingLookupController(db).Index(other, CancellationToken.None);
                Check(other.Results.Count == expected && other.Results.All(x => x.Payment.BookingId != model.Results[0].Payment.BookingId),
                    "lookup does not leak another phone's orders");
            }

            var now = DateTimeOffset.UtcNow;
            await using (var db = OpenDb())
            {
                var booking = await db.Bookings.Where(x => x.CourtId == fixture.Id).OrderBy(x => x.StartsAt).FirstAsync();
                var settings = new VnpaySandboxSettings("LOCALTEST", "local-test-key", "https://example.invalid/Payments/VnpayReturn");
                var started = await VnpayDepositStarter.StartAsync(db, booking.Id, settings, "127.0.0.1", now);
                Check(started.Status == DepositStartStatus.Created, "valid pending booking can start deposit");
                var attempt = await db.VnpayPaymentAttempts.SingleAsync(x => x.BookingId == booking.Id);
                Check(attempt.ExpiresAt == booking.CreatedAt.AddMinutes(20), "IPN gets 20-minute processing window");
                var second = await VnpayDepositStarter.StartAsync(db, booking.Id, settings, "127.0.0.1", now);
                Check(second.Status == DepositStartStatus.AttemptInProgress, "repeated deposit click cannot create a second attempt");
                var summary = await PaymentSummaryReader.GetAsync(db, booking.Id, now);
                Check(summary!.HoldExpiresAt == booking.CreatedAt.AddMinutes(15), "customer summary shows the 15-minute deadline");
                var fields = new Dictionary<string, string>
                {
                    ["vnp_TmnCode"] = settings.TmnCode, ["vnp_TxnRef"] = attempt.TxnRef,
                    ["vnp_Amount"] = (attempt.Amount * 100m).ToString("0"),
                    ["vnp_ResponseCode"] = "00", ["vnp_TransactionStatus"] = "00", ["vnp_TransactionNo"] = tag
                };
                fields["vnp_SecureHash"] = "invalid";
                Check((await VnpayIpnProcessor.ProcessAsync(db, fields, settings.TmnCode, settings.HashSecret, now)).RspCode == "97",
                    "forged IPN signature rejected");
                fields["vnp_SecureHash"] = VnpaySignature.Sign(fields, settings.HashSecret);
                var grace = booking.CreatedAt.AddMinutes(17);
                Check((await VnpayIpnProcessor.ProcessAsync(db, fields, settings.TmnCode, settings.HashSecret, grace)).RspCode == "00",
                    "valid IPN at minute 17 is accepted during grace period");
                Check((await VnpayIpnProcessor.ProcessAsync(db, fields, settings.TmnCode, settings.HashSecret, grace)).RspCode == "02" &&
                    await db.Payments.CountAsync(x => x.BookingId == booking.Id) == 1, "duplicate IPN records no extra payment");
                Check(booking.Status == "confirmed", "grace-period IPN confirms pending order");
                var remaining = booking.TotalAmount - attempt.Amount;
                Check((await RemainingPaymentService.RecordAsync(db, booking.Id, remaining + 1, "cash", now)).Status ==
                    RemainingPaymentStatus.InvalidAmount, "overpayment is rejected");
                Check((await RemainingPaymentService.RecordAsync(db, booking.Id, remaining, "cash", now)).Status ==
                    RemainingPaymentStatus.Recorded, "remaining payment can be collected");
                Check((await RemainingPaymentService.RecordAsync(db, booking.Id, 1, "cash", now)).Status ==
                    RemainingPaymentStatus.AlreadyPaid, "duplicate remaining payment is rejected");
                var service = new BookingService(db);
                await service.ChangeStatusAsync(booking.Id, "complete", CancellationToken.None);
                Check(booking.Status == "confirmed", "future order cannot be marked complete");
                booking.StartsAt = now.AddHours(-2); booking.EndsAt = now.AddHours(-1);
                await db.SaveChangesAsync();
                await service.ChangeStatusAsync(booking.Id, "complete", CancellationToken.None);
                Check(booking.Status == "completed", "fully-paid order can complete after play time");
                var pending = await db.Bookings.SingleAsync(x => x.CourtId == fixture.Id && x.Id != booking.Id);
                pending.CreatedAt = now.AddMinutes(-16);
                await db.SaveChangesAsync();
                summary = await PaymentSummaryReader.GetAsync(db, pending.Id, now);
                Check(!summary!.CanStartDeposit &&
                    (await VnpayDepositStarter.StartAsync(db, pending.Id, settings, "127.0.0.1", now)).Status == DepositStartStatus.BookingUnavailable,
                    "new deposit blocked after customer deadline");
                await service.ExpirePendingAsync(fixture.Id);
                Check(pending.Status == "pending", "hour remains reserved during processing grace");
                pending.CreatedAt = now.AddMinutes(-21);
                await db.SaveChangesAsync();
                await service.ExpirePendingAsync(fixture.Id);
                Check(pending.Status == "cancelled", "unpaid booking expires after backend deadline");
            }
            Console.WriteLine($"{checks} SQL integration checks passed.");
        }
        finally
        {
            await using var cleanup = OpenDb();
            // Only remove fixtures created and tagged by this invocation.
            var ids = await cleanup.Courts.Where(x => x.Description == tag).Select(x => x.Id).ToListAsync();
            var bookings = await cleanup.Bookings.Where(x => ids.Contains(x.CourtId)).Select(x => x.Id).ToListAsync();
            await cleanup.VnpayPaymentAttempts.Where(x => bookings.Contains(x.BookingId)).ExecuteDeleteAsync();
            await cleanup.Payments.Where(x => bookings.Contains(x.BookingId)).ExecuteDeleteAsync();
            await cleanup.Bookings.Where(x => bookings.Contains(x.Id)).ExecuteDeleteAsync();
            await cleanup.CourtBlocks.Where(x => ids.Contains(x.CourtId)).ExecuteDeleteAsync();
            await cleanup.CourtImages.Where(x => ids.Contains(x.CourtId)).ExecuteDeleteAsync();
            await cleanup.CourtOpeningHours.Where(x => ids.Contains(x.CourtId)).ExecuteDeleteAsync();
            await cleanup.Courts.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
            await cleanup.Customers.Where(x => x.Notes == tag && createdCustomerIds.Contains(x.Id)).ExecuteDeleteAsync();
        }
    }

    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
