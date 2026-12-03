using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Models;

namespace SportCourt.Web.Data;

public class SportCourtDbContext(DbContextOptions<SportCourtDbContext> options) : DbContext(options)
{
    public DbSet<Sport> Sports => Set<Sport>();
    public DbSet<Court> Courts => Set<Court>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<StaffUser> StaffUsers => Set<StaffUser>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CourtBlock> CourtBlocks => Set<CourtBlock>();
    public DbSet<CourtOpeningHour> CourtOpeningHours => Set<CourtOpeningHour>();
    public DbSet<CourtImage> CourtImages => Set<CourtImage>();
    public DbSet<VnpayPaymentAttempt> VnpayPaymentAttempts => Set<VnpayPaymentAttempt>();
    // Legacy chat storage is retained for migration compatibility; no application routes use it.
    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Sport>(e =>
        {
            e.ToTable("Sports", "dbo");
            e.Property(x => x.Code).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.Name).HasMaxLength(80);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Name).IsUnique();
        });
        modelBuilder.Entity<Court>(e =>
        {
            e.ToTable("Courts", "dbo", table => table.HasCheckConstraint(
                "CK_Courts_FootballTeamSize", "[FootballTeamSize] IS NULL OR [FootballTeamSize] IN (5, 7, 11)"));
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Location).HasMaxLength(255);
            e.Property(x => x.ImageUrl).HasMaxLength(1000);
            e.Property(x => x.HourlyRate).HasPrecision(12, 2);
            e.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.CreatedAt).HasPrecision(0);
            e.HasOne<Sport>().WithMany().HasForeignKey(x => x.SportId);
            e.HasIndex(x => new { x.SportId, x.FootballTeamSize, x.CourtNumber }).IsUnique().HasFilter(null);
        });
        modelBuilder.Entity<Customer>(e =>
        {
            e.ToTable("Customers", "dbo");
            e.Property(x => x.FullName).HasMaxLength(120);
            e.Property(x => x.Phone).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Email).HasMaxLength(255);
            e.Property(x => x.CreatedAt).HasPrecision(0);
            e.HasIndex(x => x.Phone).IsUnique();
        });
        modelBuilder.Entity<StaffUser>(e =>
        {
            e.ToTable("StaffUsers", "dbo");
            e.Property(x => x.UserName).HasMaxLength(100);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.Property(x => x.DisplayName).HasMaxLength(120);
            e.Property(x => x.CreatedAt).HasPrecision(0);
            e.HasIndex(x => x.UserName).IsUnique();
        });
        modelBuilder.Entity<Booking>(e =>
        {
            e.ToTable("Bookings", "dbo");
            e.Property(x => x.BookingCode).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.StartsAt).HasPrecision(0);
            e.Property(x => x.EndsAt).HasPrecision(0);
            e.Property(x => x.TotalAmount).HasPrecision(12, 2);
            e.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.CreatedAt).HasPrecision(0);
            e.HasIndex(x => x.BookingCode).IsUnique();
            e.HasOne<Court>().WithMany().HasForeignKey(x => x.CourtId);
            e.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId);
        });
        modelBuilder.Entity<Payment>(e =>
        {
            e.ToTable("Payments", "dbo");
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Method).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.PaidAt).HasPrecision(0);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        });
        modelBuilder.Entity<CourtBlock>(e =>
        {
            e.ToTable("CourtBlocks", "dbo");
            e.Property(x => x.StartsAt).HasPrecision(0);
            e.Property(x => x.EndsAt).HasPrecision(0);
            e.Property(x => x.Reason).HasMaxLength(255);
            e.HasOne<Court>().WithMany().HasForeignKey(x => x.CourtId);
        });
        modelBuilder.Entity<CourtOpeningHour>(e =>
        {
            e.ToTable("CourtOpeningHours", "dbo");
            e.Property(x => x.OpensAt).HasPrecision(0);
            e.Property(x => x.ClosesAt).HasPrecision(0);
            e.HasIndex(x => new { x.CourtId, x.DayOfWeek }).IsUnique();
            e.HasOne<Court>().WithMany().HasForeignKey(x => x.CourtId);
        });
        modelBuilder.Entity<CourtImage>(e =>
        {
            e.ToTable("CourtImages", "dbo");
            e.Property(x => x.ImageUrl).HasMaxLength(1000);
            e.Property(x => x.AltText).HasMaxLength(200);
            e.HasOne<Court>().WithMany().HasForeignKey(x => x.CourtId);
        });

        modelBuilder.Entity<VnpayPaymentAttempt>(e =>
        {
            e.ToTable("VnpayPaymentAttempts", "dbo");
            e.Property(x => x.TxnRef).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.GatewayTransactionNo).HasMaxLength(50).IsUnicode(false);
            e.Property(x => x.ResponseCode).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.CreatedAt).HasPrecision(0);
            e.Property(x => x.ExpiresAt).HasPrecision(0);
            e.Property(x => x.CompletedAt).HasPrecision(0);
            e.HasIndex(x => x.TxnRef).IsUnique();
            e.HasIndex(x => x.PaymentId).IsUnique().HasFilter("[PaymentId] IS NOT NULL");
            e.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ChatConversation>(e =>
        {
            e.ToTable("ChatConversations", "dbo", table =>
            {
                table.HasCheckConstraint("CK_ChatConversations_Contact", "([GuestName] IS NULL AND [GuestPhone] IS NULL) OR ([GuestName] IS NOT NULL AND [GuestPhone] IS NOT NULL AND LEN([GuestName]) >= 2 AND LEN([GuestPhone]) = 10 AND [GuestPhone] LIKE '0[35789]%' AND [GuestPhone] NOT LIKE '%[^0-9]%')");
                table.HasCheckConstraint("CK_ChatConversations_Resolution", "([ResolvedAt] IS NULL AND [ResolvedByStaffUserId] IS NULL) OR ([ResolvedAt] IS NOT NULL AND [ResolvedByStaffUserId] IS NOT NULL)");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.GuestName).HasMaxLength(120);
            e.Property(x => x.GuestPhone).HasMaxLength(11);
            e.Property(x => x.ResolvedAt).HasPrecision(3);
            e.HasIndex(x => x.GuestPhone);
            e.HasOne<StaffUser>().WithMany().HasForeignKey(x => x.ResolvedByStaffUserId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.CreatedAt).HasPrecision(3);
            e.Property(x => x.UpdatedAt).HasPrecision(3);
            e.HasIndex(x => x.UpdatedAt);
        });
        modelBuilder.Entity<ChatMessage>(e =>
        {
            e.ToTable("ChatMessages", "dbo");
            e.Property(x => x.Content).HasMaxLength(1000);
            e.Property(x => x.SenderName).HasMaxLength(120);
            e.Property(x => x.SentAt).HasPrecision(3);
            e.HasOne<ChatConversation>().WithMany().HasForeignKey(x => x.ConversationId);
            e.HasOne<StaffUser>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.ConversationId, x.ClientMessageId }).IsUnique();
            e.HasIndex(x => new { x.ConversationId, x.Id });
        });

        modelBuilder.Entity<Sport>().HasData(
            new Sport { Id = 1, Code = "football", Name = "Bóng đá" },
            new Sport { Id = 2, Code = "volleyball", Name = "Bóng chuyền" },
            new Sport { Id = 3, Code = "basketball", Name = "Bóng rổ" },
            new Sport { Id = 4, Code = "pickleball", Name = "Pickleball" },
            new Sport { Id = 5, Code = "badminton", Name = "Cầu lông" });
    }
}
