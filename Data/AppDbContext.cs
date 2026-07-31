using Microsoft.EntityFrameworkCore;
using SmartCity.Api.Data.Entities;

namespace SmartCity.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<OrganizationType> OrganizationTypes => Set<OrganizationType>();
    public DbSet<Organization>     Organizations     => Set<Organization>();
    public DbSet<Building>         Buildings         => Set<Building>();
    public DbSet<Room>             Rooms             => Set<Room>();
    public DbSet<Sensor>           Sensors           => Set<Sensor>();
    public DbSet<SensorReading>    SensorReadings    => Set<SensorReading>();
    public DbSet<AlertThreshold>   AlertThresholds   => Set<AlertThreshold>();
    public DbSet<Alert>            Alerts            => Set<Alert>();
    public DbSet<User>              Users              => Set<User>();
    public DbSet<KnowledgeResource> KnowledgeResources => Set<KnowledgeResource>();
    public DbSet<Murojaat>          Murojaatlar        => Set<Murojaat>();
    public DbSet<Mfy>               Mfylar             => Set<Mfy>();
    public DbSet<Cemetery>          Cemeteries         => Set<Cemetery>();
    public DbSet<ObodonProject>     ObodonProjects     => Set<ObodonProject>();
    public DbSet<ProtectedTree>     ProtectedTrees     => Set<ProtectedTree>();
    public DbSet<ObodonStatistic>   ObodonStatistics   => Set<ObodonStatistic>();
    public DbSet<LicenseSetting>    LicenseSettings    => Set<LicenseSetting>();
    public DbSet<AuditLog>          AuditLogs          => Set<AuditLog>();
    public DbSet<Employee>          Employees          => Set<Employee>();
    public DbSet<Vehicle>           Vehicles           => Set<Vehicle>();
    public DbSet<UserModule>        UserModules        => Set<UserModule>();
    public DbSet<UserDistrict>      UserDistricts      => Set<UserDistrict>();
    public DbSet<MedCheckup>        MedCheckups        => Set<MedCheckup>();
    public DbSet<DepartmentLabel>   DepartmentLabels   => Set<DepartmentLabel>();
    public DbSet<VehicleAssignment> VehicleAssignments => Set<VehicleAssignment>();
    public DbSet<FuqaroYordam>     FuqaroYordamlar      => Set<FuqaroYordam>();
    public DbSet<FuqaroYordamRasm> FuqaroYordamRasmlari => Set<FuqaroYordamRasm>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ── OrganizationType ─────────────────────────────────────
        b.Entity<OrganizationType>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        // ── Organization ─────────────────────────────────────────
        b.Entity<Organization>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.District).HasMaxLength(100);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Type).WithMany(t => t.Organizations)
             .HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.TypeId);
            e.HasIndex(x => x.District);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── Building ─────────────────────────────────────────────
        b.Entity<Building>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Organization).WithMany(o => o.Buildings)
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── Room ─────────────────────────────────────────────────
        b.Entity<Room>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.RoomType).HasMaxLength(50);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Building).WithMany(b => b.Rooms)
             .HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.BuildingId);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── Sensor ───────────────────────────────────────────────
        b.Entity<Sensor>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.SerialNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.Token).HasMaxLength(255).IsRequired();
            e.Property(x => x.SensorType).HasDefaultValue(SensorType.DHT22);
            e.Property(x => x.NvsSecret).HasMaxLength(255);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.SerialNumber).IsUnique();
            e.HasIndex(x => x.Token).IsUnique();
            e.HasOne(x => x.Room).WithMany(r => r.Sensors)
             .HasForeignKey(x => x.RoomId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.RoomId);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── SensorReading ────────────────────────────────────────
        b.Entity<SensorReading>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Temperature).HasPrecision(5, 2);
            e.Property(x => x.Humidity).HasPrecision(5, 2);
            e.HasOne(x => x.Sensor).WithMany(s => s.Readings)
             .HasForeignKey(x => x.SensorId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.SensorId, x.RecordedAt });
            e.HasIndex(x => x.RecordedAt);
        });

        // ── AlertThreshold ───────────────────────────────────────
        b.Entity<AlertThreshold>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TempMin).HasPrecision(5, 2);
            e.Property(x => x.TempMax).HasPrecision(5, 2);
            e.Property(x => x.HumidityMin).HasPrecision(5, 2);
            e.Property(x => x.HumidityMax).HasPrecision(5, 2);
            e.HasOne(x => x.Sensor).WithOne(s => s.Threshold)
             .HasForeignKey<AlertThreshold>(x => x.SensorId)
             .OnDelete(DeleteBehavior.Cascade)
             .IsRequired(false);
        });

        // ── Alert ────────────────────────────────────────────────
        b.Entity<Alert>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.AlertType).HasMaxLength(30).IsRequired();
            e.Property(x => x.Severity).HasMaxLength(10);
            e.Property(x => x.Value).HasPrecision(7, 2);
            e.Property(x => x.Threshold).HasPrecision(7, 2);
            e.HasOne(x => x.Sensor).WithMany(s => s.Alerts)
             .HasForeignKey(x => x.SensorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ResolvedBy).WithMany()
             .HasForeignKey(x => x.ResolvedById).OnDelete(DeleteBehavior.SetNull)
             .IsRequired(false);
            e.HasIndex(x => new { x.IsResolved, x.CreatedAt });
            e.HasIndex(x => x.SensorId);
        });

        // ── User ─────────────────────────────────────────────────
        b.Entity<User>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(255).IsRequired();
            e.Property(x => x.Role).HasMaxLength(30);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasOne(x => x.Organization).WithMany(o => o.Users)
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.SetNull)
             .IsRequired(false);
        });

        // ── UserModule ───────────────────────────────────────────
        b.Entity<UserModule>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ModuleKey).HasMaxLength(50).IsRequired();
            e.HasOne(x => x.User).WithMany(u => u.UserModules)
             .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => new { x.UserId, x.ModuleKey }).IsUnique();
        });

        // ── UserDistrict ─────────────────────────────────────────
        b.Entity<UserDistrict>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.District).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.User).WithMany(u => u.UserDistricts)
             .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UserId);
        });

        // ── KnowledgeResource ────────────────────────────────────
        b.Entity<KnowledgeResource>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.Property(x => x.Category).HasMaxLength(100);
            e.Property(x => x.ResourceType).HasMaxLength(50);
            e.Property(x => x.Author).HasMaxLength(200);
            e.Property(x => x.Url).HasMaxLength(500);
            e.Property(x => x.Tags).HasMaxLength(300);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.IsDeleted);
            e.HasIndex(x => x.Category);
        });

        // ── Mfy ──────────────────────────────────────────────────
        b.Entity<Mfy>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.District).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.District);
            e.HasIndex(x => new { x.Name, x.District }).IsUnique();
        });

        // ── Murojaat ─────────────────────────────────────────────
        b.Entity<Murojaat>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.IsmFamiliya).HasMaxLength(200).IsRequired();
            e.Property(x => x.Telefon).HasMaxLength(20);
            e.Property(x => x.Kategoriya).HasMaxLength(50);
            e.Property(x => x.Holat).HasMaxLength(30);
            e.Property(x => x.MfyNomi).HasMaxLength(200);
            e.Property(x => x.TashkilotNomi).HasMaxLength(255);
            e.HasOne(x => x.Mfy).WithMany()
             .HasForeignKey(x => x.MfyId).OnDelete(DeleteBehavior.SetNull)
             .IsRequired(false);
            e.HasOne(x => x.Tashkilot).WithMany()
             .HasForeignKey(x => x.TashkilotId).OnDelete(DeleteBehavior.SetNull)
             .IsRequired(false);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.Holat);
            e.HasIndex(x => x.KirimVaqti);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── Cemetery ─────────────────────────────────────────────
        b.Entity<Cemetery>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.District).HasMaxLength(100);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Lat).HasPrecision(10, 6);
            e.Property(x => x.Lon).HasPrecision(10, 6);
            e.Property(x => x.AreaHa).HasPrecision(8, 2);
            e.Property(x => x.ManagerName).HasMaxLength(200);
            e.Property(x => x.ManagerPhone).HasMaxLength(30);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.District);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── ObodonProject ─────────────────────────────────────────
        b.Entity<ObodonProject>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(300).IsRequired();
            e.Property(x => x.Type).HasMaxLength(100);
            e.Property(x => x.Status).HasMaxLength(30).HasDefaultValue("planned");
            e.Property(x => x.Budget).HasPrecision(16, 2);
            e.Property(x => x.Spent).HasPrecision(16, 2);
            e.Property(x => x.Location).HasMaxLength(300);
            e.Property(x => x.Lat).HasPrecision(10, 6);
            e.Property(x => x.Lon).HasPrecision(10, 6);
            e.Property(x => x.Responsible).HasMaxLength(200);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── ProtectedTree ─────────────────────────────────────────
        b.Entity<ProtectedTree>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.TreeType).HasMaxLength(150).IsRequired();
            e.Property(x => x.Location).HasMaxLength(300);
            e.Property(x => x.Status).HasMaxLength(30).HasDefaultValue("healthy");
            e.Property(x => x.Reason).HasMaxLength(300);
            e.Property(x => x.EcoNumber).HasMaxLength(50);
            e.Property(x => x.Lat).HasPrecision(10, 6);
            e.Property(x => x.Lon).HasPrecision(10, 6);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.TreeType);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── ObodonStatistic ───────────────────────────────────────
        b.Entity<ObodonStatistic>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.IrrigatedLandHa).HasPrecision(8, 2);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasIndex(x => x.Year).IsUnique();
        });

        // ── LicenseSetting ─────────────────────────────────────────
        b.Entity<LicenseSetting>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.LastSeq).HasDefaultValue(0);
            e.Property(x => x.IsTerminated).HasDefaultValue(false);
        });

        // ── AuditLog ──────────────────────────────────────────────
        b.Entity<AuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(50).IsRequired();
            e.Property(x => x.UserEmail).HasMaxLength(255);
            e.Property(x => x.EntityType).HasMaxLength(80);
            e.Property(x => x.EntityId).HasMaxLength(50);
            e.Property(x => x.IpAddress).HasMaxLength(50);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => x.Action);
            e.HasIndex(x => x.UserId);
        });

        // ── Employee ──────────────────────────────────────────────
        b.Entity<Employee>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Position).HasMaxLength(200).IsRequired();
            e.Property(x => x.Department).HasMaxLength(50);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.PhoneNumber).HasMaxLength(30);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.Department);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── DepartmentLabel ───────────────────────────────────────
        b.Entity<DepartmentLabel>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => new { x.OrgId, x.Name }).IsUnique();
        });

        // ── MedCheckup ────────────────────────────────────────────
        b.Entity<MedCheckup>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Position).HasMaxLength(200).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("pending");
            e.Property(x => x.Notes).HasMaxLength(500);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── Vehicle ───────────────────────────────────────────────
        b.Entity<Vehicle>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Category).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Model).HasMaxLength(100).IsRequired();
            e.Property(x => x.PlateNumber).HasMaxLength(30);
            e.Property(x => x.Notes).HasMaxLength(300);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.Category);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── VehicleAssignment (Toza hudud — mashina→mahalla jadvali) ─
        b.Entity<VehicleAssignment>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.VehicleName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Boshlanish).HasMaxLength(5).IsRequired();
            e.Property(x => x.Tugash).HasMaxLength(5).IsRequired();
            e.Property(x => x.Izoh).HasMaxLength(300);
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Mfy).WithMany()
             .HasForeignKey(x => x.MfyId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.WialonVehicleId);
            e.HasIndex(x => x.Kun);
            e.HasIndex(x => x.IsDeleted);
        });

        // ── FuqaroYordam (Norozi kayfiyat — yordam jurnali) ──────────
        b.Entity<FuqaroYordam>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.IsmFamiliya).HasMaxLength(200).IsRequired();
            e.Property(x => x.Kocha).HasMaxLength(300).IsRequired();
            e.Property(x => x.TelRaqam).HasMaxLength(30);
            e.Property(x => x.Tavsif).HasMaxLength(2000).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Org).WithMany()
             .HasForeignKey(x => x.OrgId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Mfy).WithMany()
             .HasForeignKey(x => x.MfyId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrgId);
            e.HasIndex(x => x.MfyId);
            e.HasIndex(x => x.IsDeleted);
            e.HasIndex(x => x.CreatedDate);
        });

        // ── FuqaroYordamRasm ──────────────────────────────────────────
        b.Entity<FuqaroYordamRasm>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FilePath).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.FuqaroYordam).WithMany(x => x.Rasmlar)
             .HasForeignKey(x => x.FuqaroYordamId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.FuqaroYordamId);
        });

        // ── Seed: Mfylar (Andijon viloyati) ─────────────────────
        b.Entity<Mfy>().HasData(
            new Mfy { Id =  1, Name = "Markaziy",          District = "Andijon shahar", IsActive = true },
            new Mfy { Id =  2, Name = "Yangibozor",        District = "Andijon shahar", IsActive = true },
            new Mfy { Id =  3, Name = "Bog'iston",         District = "Andijon shahar", IsActive = true },
            new Mfy { Id =  4, Name = "Navoi",             District = "Andijon shahar", IsActive = true },
            new Mfy { Id =  5, Name = "Yangiobod",         District = "Andijon shahar", IsActive = true },
            new Mfy { Id =  6, Name = "Uy-qurilish",       District = "Andijon shahar", IsActive = true },
            new Mfy { Id =  7, Name = "Asaka Markaziy",    District = "Asaka tumani",   IsActive = true },
            new Mfy { Id =  8, Name = "Yangi hayot",       District = "Asaka tumani",   IsActive = true },
            new Mfy { Id =  9, Name = "Shahrixon Markaziy",District = "Shahrixon tumani", IsActive = true },
            new Mfy { Id = 10, Name = "Guliston",          District = "Shahrixon tumani", IsActive = true },
            new Mfy { Id = 11, Name = "Jalaqudug' Markaziy",District = "Jalaqudug' tumani", IsActive = true },
            // 2019-yilda Bo'z tumani → Bo'ston tumaniga qayta nomlangan (gazeta.uz, 2019-10-12)
            new Mfy { Id = 12, Name = "Bo'ston MFY",       District = "Bo'ston tumani", IsActive = true },
            new Mfy { Id = 13, Name = "Xo'jaobod MFY",    District = "Xo'jaobod tumani", IsActive = true },
            new Mfy { Id = 14, Name = "Bulоqboshi MFY",   District = "Buloqboshi tumani", IsActive = true },
            new Mfy { Id = 15, Name = "Oltinko'l MFY",    District = "Oltinko'l tumani", IsActive = true },
            new Mfy { Id = 16, Name = "Paxtaobod MFY",    District = "Paxtaobod tumani", IsActive = true },
            new Mfy { Id = 17, Name = "Qo'rg'ontepa MFY", District = "Qo'rg'ontepa tumani", IsActive = true },
            new Mfy { Id = 18, Name = "Ulug'nor MFY",     District = "Ulug'nor tumani", IsActive = true },
            new Mfy { Id = 19, Name = "Izboskan MFY",     District = "Izboskan tumani", IsActive = true },
            new Mfy { Id = 20, Name = "Marhamat MFY",     District = "Marhamat tumani", IsActive = true },
            new Mfy { Id = 21, Name = "Baliqchi MFY",     District = "Baliqchi tumani", IsActive = true },
            // Qo'shtepa — Oltinko'l tumani ichidagi shaharcha (mustaqil tuman emas), MFY sifatida shu tumanga biriktirildi
            new Mfy { Id = 22, Name = "Qo'shtepa MFY",   District = "Oltinko'l tumani", IsActive = true },
            new Mfy { Id = 23, Name = "Xonobod MFY",      District = "Xonobod tumani",  IsActive = true },
            // Andijon tumani — Andijon shahridan mustaqil, alohida tuman (avval seed'da yo'q edi)
            new Mfy { Id = 24, Name = "Andijon tumani Markaziy", District = "Andijon tumani", IsActive = true }
        );

        // ── Seed: ObodonStatistic 2026 ────────────────────────────
        b.Entity<ObodonStatistic>().HasData(new ObodonStatistic
        {
            Id = 1, Year = 2026,
            IrrigatedLandHa = 67.9,
            TreeCount    = 21_250_000,
            FlowerCount  = 340_350_000,
            VehicleTotal = 14, VehicleWorking = 10,
            IsActive = true, IsDeleted = false,
            CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        // ── Seed: OrganizationTypes ──────────────────────────────
        // IsCitizenFacing = true bo'lgan turlar Telegram bot'dagi fuqarolar murojaat
        // tanlovida ko'rinadi (TelegramBotService.cs).
        b.Entity<OrganizationType>().HasData(
            new OrganizationType { Id = 1, Name = "Bog'cha",                     Icon = "baby",     Color = "#f59e0b", IsCitizenFacing = false, Sector = "Ta'lim" },
            new OrganizationType { Id = 2, Name = "Maktab",                      Icon = "school",   Color = "#3b82f6", IsCitizenFacing = false, Sector = "Ta'lim" },
            new OrganizationType { Id = 3, Name = "Davlat tashkiloti",           Icon = "building", Color = "#8b5cf6", IsCitizenFacing = true,  Sector = "Boshqa" },
            new OrganizationType { Id = 4, Name = "Obodonlashtirish boshqarmasi", Icon = "tree",     Color = "#16a34a", IsCitizenFacing = true,  Sector = "Obodonlashtirish" }
        );

        // ── Seed: Global AlertThreshold ──────────────────────────
        b.Entity<AlertThreshold>().HasData(new AlertThreshold
        {
            Id = 1, SensorId = null, OrgTypeId = null,
            TempMin = 16, TempMax = 30,
            HumidityMin = 30, HumidityMax = 80,
            OfflineAfterMinutes = 5,
            IsActive = true,
            UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        // ── Seed: Developer/SuperAdmin user ──────────────────────
        b.Entity<User>().HasData(new User
        {
            Id = 1,
            OrgId = null,
            Name = "Oybek",
            Email = "oybek@gmail.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"),
            Role = "developer",
            IsActive = true,
            IsDeleted = false,
            CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        // ── Seed: Test org → building → room → sensor ────────────
        b.Entity<Organization>().HasData(new Organization
        {
            Id = 1, TypeId = 2,
            Name = "1-maktab", FullName = "Andijon 1-umumiy o'rta ta'lim maktabi",
            Address = "Andijon sh., Navoi ko'chasi 5",
            Latitude = 40.7821, Longitude = 72.3442,
            IsActive = true, IsDeleted = false,
            CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        b.Entity<Building>().HasData(new Building
        {
            Id = 1, OrgId = 1,
            Name = "Asosiy bino", Floors = 3,
            IsActive = true, IsDeleted = false,
            CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        b.Entity<Room>().HasData(new Room
        {
            Id = 1, BuildingId = 1,
            Name = "1-sinf xonasi", Floor = 1,
            RoomNumber = "101", RoomType = "classroom",
            IsActive = true, IsDeleted = false,
            CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });

        b.Entity<Sensor>().HasData(new Sensor
        {
            Id = 1, RoomId = 1,
            SerialNumber = "ESP32-TEST-001",
            SensorType = SensorType.DHT22,
            Token = "sk_test_smartcity_2026",
            NvsSecret = "REDACTED_DEVICE_SECRET",
            LocationDesc = "Shimoliy devor",
            IsActive = true, IsDeleted = false,
            InstalledAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
    }
}
