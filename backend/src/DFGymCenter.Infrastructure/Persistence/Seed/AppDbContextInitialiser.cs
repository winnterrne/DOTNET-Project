using DFGymCenter.Application.Common.Helpers;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Enums;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DFGymCenter.Infrastructure.Persistence.Seed;

/// <summary>
/// Bộ khởi tạo và cứu hộ Database tự động (Defense Readiness - Task 1-A).
/// Dù giảng viên có xóa/drop toàn bộ Database khi chấm bài, khi API khởi động lại
/// hệ thống sẽ tự động chạy Migration / tạo lại 28 bảng từ AppDbContext (Fluent API) và nạp đầy đủ Seed Data (1-A).
/// </summary>
public class AppDbContextInitialiser
{
    private readonly ILogger<AppDbContextInitialiser> _logger;
    private readonly AppDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly IConfiguration? _configuration;

    public AppDbContextInitialiser(
        ILogger<AppDbContextInitialiser> logger,
        AppDbContext context,
        ITokenService tokenService,
        IConfiguration? configuration = null)
    {
        _logger = logger;
        _context = context;
        _tokenService = tokenService;
        _configuration = configuration;
    }

    public async Task InitialiseAsync()
    {
        var migrationConnectionString = PostgresConnectionStringResolver.ResolveMigrationConnectionString(_configuration);
        var currentConnectionString = _context.Database.GetConnectionString();
        var useSeparateMigrationContext = !string.IsNullOrWhiteSpace(migrationConnectionString)
            && !string.Equals(currentConnectionString, migrationConnectionString, StringComparison.Ordinal);

        if (!useSeparateMigrationContext)
        {
            await ApplySchemaAsync(_context, allowReset: PostgresConnectionStringResolver.IsLocalHost(migrationConnectionString));
            return;
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(migrationConnectionString, b => b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
            .Options;

        await using var migrationContext = new AppDbContext(options);
        await ApplySchemaAsync(migrationContext, allowReset: PostgresConnectionStringResolver.IsLocalHost(migrationConnectionString));
    }

    private async Task ApplySchemaAsync(AppDbContext context, bool allowReset)
    {
        const int maxRemoteAttempts = 3;
        var attempt = 0;

        while (true)
        {
            attempt++;
            try
            {
                _logger.LogInformation("Đang kiểm tra và khởi tạo AppDbContext (28 Entities Fluent API)...");
                await MigrateOrCreateAsync(context);
                _logger.LogInformation("Khởi tạo cấu trúc 28 bảng Database thành công.");
                return;
            }
            catch (Exception ex) when (allowReset)
            {
                _logger.LogWarning(ex, "MigrateAsync gặp xung đột schema cũ, đang tự động tái tạo từ AppDbContext Fluent API...");
                try
                {
                    await context.Database.EnsureDeletedAsync();
                    await MigrateOrCreateAsync(context);
                    return;
                }
                catch (Exception innerEx)
                {
                    _logger.LogError(innerEx, "Đã xảy ra lỗi trong quá trình khởi tạo Database.");
                    throw;
                }
            }
            catch (Exception ex) when (!allowReset && attempt < maxRemoteAttempts && IsTransientStartupException(ex))
            {
                _logger.LogWarning(
                    ex,
                    "Kết nối PostgreSQL từ xa tạm thời thất bại (lần {Attempt}/{Max}), thử lại sau 2 giây...",
                    attempt,
                    maxRemoteAttempts);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Đã xảy ra lỗi trong quá trình migrate Database (bỏ qua EnsureDeletedAsync trên remote host).");
                throw;
            }
        }
    }

    private static bool IsTransientStartupException(Exception ex)
    {
        if (ex is TimeoutException)
            return true;

        if (ex is NpgsqlException npgEx)
            return npgEx.IsTransient || npgEx.InnerException is TimeoutException or System.Net.Sockets.SocketException;

        return ex.InnerException != null && IsTransientStartupException(ex.InnerException);
    }

    private static async Task MigrateOrCreateAsync(AppDbContext context)
    {
        var migrations = context.Database.GetMigrations();
        if (migrations.Any())
        {
            await context.Database.MigrateAsync();
        }
        else
        {
            await context.Database.EnsureCreatedAsync();
        }
    }

    public async Task SeedAsync()
    {
        try
        {
            await TrySeedAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Đã xảy ra lỗi khi Seed dữ liệu ban đầu (1-A).");
            throw;
        }
    }

    private async Task TrySeedAsync()
    {
        // 1. Seed Chi nhánh (Branches)
        if (!await _context.Branches.AnyAsync())
        {
            _logger.LogInformation("Đang tiến hành Seed danh sách chi nhánh TP.HCM...");

            var branches = new List<Branch>
            {
                new()
                {
                    Name = "DF Gym Center - Chi nhánh Bến Nghé",
                    District = "Quận 1",
                    Address = "12 Lê Thánh Tôn, Phường Bến Nghé, Quận 1, TP.HCM",
                    PhoneNumber = "028 3822 1111",
                    OpenTime = new TimeSpan(5, 30, 0),
                    CloseTime = new TimeSpan(22, 30, 0),
                    OperatingHours = "05:30 - 22:30",
                    RoomsJson = "[\"Studio A (Yoga/Pilates)\",\"Studio B (Boxing/HIIT)\",\"Khu Cardio\",\"Khu Tạ Tự Do\",\"Phòng PT Private\"]",
                    Status = "ACTIVE",
                    IsActive = true
                },
                new()
                {
                    Name = "DF Gym Center - Chi nhánh Phú Mỹ Hưng",
                    District = "Quận 7",
                    Address = "105 Tôn Dật Tiên, Tân Phong, Quận 7, TP.HCM",
                    PhoneNumber = "028 5410 2222",
                    OpenTime = new TimeSpan(5, 30, 0),
                    CloseTime = new TimeSpan(22, 0, 0),
                    OperatingHours = "05:30 - 22:00",
                    RoomsJson = "[\"Studio A\",\"Phòng Cycling\",\"Khu Tạ Tự Do\",\"Khu Stretching\"]",
                    Status = "ACTIVE",
                    IsActive = true
                },
                new()
                {
                    Name = "DF Gym Center - Chi nhánh Sân Bay",
                    District = "Tân Bình",
                    Address = "18 Hồng Hà, Phường 2, Quận Tân Bình, TP.HCM",
                    PhoneNumber = "028 3848 3333",
                    OpenTime = new TimeSpan(5, 0, 0),
                    CloseTime = new TimeSpan(23, 0, 0),
                    OperatingHours = "05:00 - 23:00",
                    RoomsJson = "[\"Studio A\",\"Studio HIIT\",\"Khu Máy Strength\"]",
                    Status = "ACTIVE",
                    IsActive = true
                },
                new()
                {
                    Name = "DF Gym Center - Chi nhánh Landmark",
                    District = "Bình Thạnh",
                    Address = "208 Nguyễn Hữu Cảnh, Phường 22, Bình Thạnh, TP.HCM",
                    PhoneNumber = "028 3512 4444",
                    OpenTime = new TimeSpan(5, 30, 0),
                    CloseTime = new TimeSpan(22, 0, 0),
                    OperatingHours = "05:30 - 22:00",
                    RoomsJson = "[\"Studio Panorama\",\"Phòng Pilates\",\"Phòng PT VIP\"]",
                    Status = "ACTIVE",
                    IsActive = true
                }
            };

            await _context.Branches.AddRangeAsync(branches);
            await _context.SaveChangesAsync();
        }

        var firstBranch = await _context.Branches
            .OrderBy(b => b.Name)
            .FirstOrDefaultAsync(b => b.Name.Contains("Bến Nghé"))
            ?? await _context.Branches.OrderBy(b => b.Name).FirstAsync();

        // 2. Seed Users (Admin, Staff/Lễ tân, Trainer/HLV, Members/Hội viên) — Mật khẩu mặc định: 123456
        if (!await _context.Users.AnyAsync())
        {
            _logger.LogInformation("Đang tiến hành Seed tài khoản mẫu (Admin, Lễ tân, HLV, Hội viên)...");
            var defaultPasswordHash = _tokenService.HashPassword("123456");

            var adminUser = new User
            {
                Email = "admin@dfgym.vn",
                UserName = "admin",
                FullName = "Quản trị viên DFGym",
                PasswordHash = defaultPasswordHash,
                Phone = "0909000001",
                Role = UserRole.Admin,
                Status = UserStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            var staffUser = new User
            {
                Email = "letan@dfgym.vn",
                UserName = "letan_q1",
                FullName = "Phạm Thu Hà (Lễ tân)",
                PasswordHash = defaultPasswordHash,
                Phone = "0909000002",
                Role = UserRole.Staff,
                Status = UserStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            var staffProfile = new Staff
            {
                UserId = staffUser.Id,
                BranchId = firstBranch.Id,
                Position = "Receptionist"
            };

            var trainerUser = new User
            {
                Email = "pt@dfgym.vn",
                UserName = "hlv_minhkhoi",
                FullName = "Trần Minh Khôi (HLV)",
                PasswordHash = defaultPasswordHash,
                Phone = "0909000003",
                Role = UserRole.Trainer,
                Status = UserStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            var trainerProfile = new Trainer
            {
                UserId = trainerUser.Id,
                BranchId = firstBranch.Id,
                Specialty = "Strength, Hypertrophy, HIIT",
                ExperienceYears = 6,
                Bio = "Huấn luyện viên chứng chỉ NASM-CPT với hơn 6 năm kinh nghiệm huấn luyện thực chiến."
            };

            var memberUser1 = new User
            {
                Email = "hoivien@dfgym.vn",
                UserName = "hoivien",
                FullName = "Nguyễn Hoàng Nam",
                PasswordHash = defaultPasswordHash,
                Phone = "0901234567",
                Role = UserRole.Member,
                Status = UserStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            var member1 = new Member
            {
                UserId = memberUser1.Id,
                Address = "45 Nguyễn Huệ, Quận 1, TP.HCM",
                DateOfBirth = new DateTime(1998, 5, 15),
                Gender = "male"
            };
            var card1 = new MemberCard
            {
                MemberId = member1.Id,
                CardCode = "DF-1001",
                Status = "ACTIVE"
            };

            var memberUser2 = new User
            {
                Email = "minhanh@dfgym.vn",
                UserName = "minhanh",
                FullName = "Lê Minh Anh",
                PasswordHash = defaultPasswordHash,
                Phone = "0902345678",
                Role = UserRole.Member,
                Status = UserStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            var member2 = new Member
            {
                UserId = memberUser2.Id,
                Address = "120 Nguyễn Thị Thập, Quận 7, TP.HCM",
                DateOfBirth = new DateTime(2000, 8, 20),
                Gender = "female"
            };
            var card2 = new MemberCard
            {
                MemberId = member2.Id,
                CardCode = "DF-1002",
                Status = "ACTIVE"
            };

            var branchesByDistrict = await _context.Branches.ToListAsync();
            Branch ResolveBranch(string keyword) =>
                branchesByDistrict.FirstOrDefault(b => b.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                ?? firstBranch;

            var additionalTrainerSeeds = new[]
            {
                ("lan.yoga@dfgym.vn", "hlv_ngoclan", "Nguyễn Ngọc Lan", "0918000101", "Bến Nghé", "Yoga, Pilates, Stretching", 5, "RYT-200 Yoga Alliance, STOTT Pilates"),
                ("bao.boxing@dfgym.vn", "hlv_quocbao", "Lê Quốc Bảo", "0918000102", "Bến Nghé", "Boxing, Kickboxing, HIIT", 6, "NASM-CPT, HLV Boxing Quốc Gia"),
                ("dat.strength@dfgym.vn", "hlv_thanhdat", "Võ Thành Đạt", "0918000103", "Bến Nghé", "Strength, Powerlifting, Tạ tự do", 7, "CSCS, ACE Personal Trainer"),
                ("vy.cycling@dfgym.vn", "hlv_thaovy", "Trần Thảo Vy", "0918000104", "Phú Mỹ Hưng", "Cycling, Cardio, Đốt mỡ", 4, "Spinning Certified Instructor, ACE-CPT"),
                ("long.hypertrophy@dfgym.vn", "hlv_hoanglong", "Phạm Hoàng Long", "0918000105", "Phú Mỹ Hưng", "Hypertrophy, Bodybuilding, Dinh dưỡng", 6, "ISSA-CPT, Precision Nutrition L1"),
                ("chau.pilates@dfgym.vn", "hlv_minhchau", "Đặng Minh Châu", "0918000106", "Phú Mỹ Hưng", "Pilates, Stretching, Core", 5, "BASI Pilates, NASM-CES"),
                ("phat.hiit@dfgym.vn", "hlv_tanphat", "Huỳnh Tấn Phát", "0918000107", "Sân Bay", "HIIT, Functional, Tabata", 4, "CrossFit Level 1, ACE-CPT"),
                ("anh.fitness@dfgym.vn", "hlv_phuonganh", "Bùi Phương Anh", "0918000108", "Sân Bay", "Strength, Giảm mỡ, Yoga", 5, "NASM-CPT, RYT-200"),
                ("huy.ptvip@dfgym.vn", "hlv_giahuy", "Ngô Gia Huy", "0918000109", "Landmark", "PT Private, Body Recomposition, Strength", 8, "NSCA-CPT, FMS Level 2"),
                ("linh.pilates@dfgym.vn", "hlv_mylinh", "Trương Mỹ Linh", "0918000110", "Landmark", "Pilates, Yoga Flow, Phục hồi cơ", 5, "Polestar Pilates, RYT-200")
            };

            var extraTrainerUsers = new List<User>();
            var extraTrainers = new List<Trainer>();
            foreach (var (email, userName, fullName, phone, branchKey, specialty, exp, certs) in additionalTrainerSeeds)
            {
                var u = new User
                {
                    Email = email,
                    UserName = userName,
                    FullName = fullName,
                    PasswordHash = defaultPasswordHash,
                    Phone = phone,
                    Role = UserRole.Trainer,
                    Status = UserStatus.Active,
                    CreatedAt = DateTime.UtcNow
                };
                extraTrainerUsers.Add(u);
                extraTrainers.Add(new Trainer
                {
                    UserId = u.Id,
                    BranchId = ResolveBranch(branchKey).Id,
                    Specialty = specialty,
                    ExperienceYears = exp,
                    Bio = $"Huấn luyện viên chuyên môn {specialty} tại {ResolveBranch(branchKey).Name}.",
                    Certifications = certs
                });
            }

            await _context.Users.AddRangeAsync(adminUser, staffUser, trainerUser, memberUser1, memberUser2);
            await _context.Users.AddRangeAsync(extraTrainerUsers);
            await _context.Staff.AddAsync(staffProfile);
            await _context.Trainers.AddAsync(trainerProfile);
            await _context.Trainers.AddRangeAsync(extraTrainers);
            await _context.Members.AddRangeAsync(member1, member2);
            await _context.MemberCards.AddRangeAsync(card1, card2);
            await _context.SaveChangesAsync();

            // 3. Seed Gói hội viên (MembershipPlans) & Đăng ký gói (Memberships gồm Branch_Id)
            if (!await _context.MembershipPlans.AnyAsync())
            {
                var planStandard = new MembershipPlan
                {
                    Name = "Gói Standard 1 Tháng",
                    DurationDays = 30,
                    Price = 790_000m,
                    PriorityLevel = 1,
                    MaxBookingsPerMonth = 12,
                    MaxFreezeTimes = 0,
                    MaxFreezeDays = 0,
                    IsAllBranches = false,
                    PlanType = "MEMBERSHIP",
                    PtSessions = 0
                };

                var planVip = new MembershipPlan
                {
                    Name = "Gói VIP All-Pass 6 Tháng",
                    DurationDays = 180,
                    Price = 4_200_000m,
                    PriorityLevel = 3,
                    MaxBookingsPerMonth = 60,
                    MaxFreezeTimes = 2,
                    MaxFreezeDays = 30,
                    IsAllBranches = true,
                    PlanType = "MEMBERSHIP",
                    PtSessions = 5
                };

                await _context.MembershipPlans.AddRangeAsync(planStandard, planVip);
                await _context.PlanBranches.AddAsync(new PlanBranch
                {
                    PlanId = planStandard.Id,
                    BranchId = firstBranch.Id
                });

                var activeMembership = new Membership
                {
                    MemberId = member1.Id,
                    PlanId = planVip.Id,
                    BranchId = firstBranch.Id,
                    StartDate = DateTime.UtcNow.AddDays(-15),
                    EndDate = DateTime.UtcNow.AddDays(165),
                    RemainingSessions = 5,
                    Status = MembershipStatus.Active
                };

                var payment = new Payment
                {
                    MembershipId = activeMembership.Id,
                    Amount = planVip.Price,
                    Method = "ZaloPay",
                    Status = PaymentStatus.Completed,
                    GatewayTxnCode = "TXN-SEED-001",
                    CreatedAt = DateTime.UtcNow.AddDays(-15),
                    PaidAt = DateTime.UtcNow.AddDays(-15)
                };

                await _context.Memberships.AddAsync(activeMembership);
                await _context.Payments.AddAsync(payment);
                await _context.SaveChangesAsync();
            }

            // Bổ sung gói PT 1-kèm-1 nếu chưa có
            if (!await _context.MembershipPlans.AnyAsync(p => p.PlanType == "PT" || p.PlanType == "PT_PACKAGE"))
            {
                await _context.MembershipPlans.AddRangeAsync(
                    new MembershipPlan
                    {
                        Name = "Gói PT 10 Buổi Cá Nhân",
                        DurationDays = 60,
                        Price = 3_500_000m,
                        PriorityLevel = 1,
                        MaxBookingsPerMonth = 0,
                        MaxFreezeTimes = 0,
                        MaxFreezeDays = 0,
                        IsAllBranches = true,
                        PlanType = "PT",
                        PtSessions = 10
                    },
                    new MembershipPlan
                    {
                        Name = "Gói PT 20 Buổi Chuyên Sâu",
                        DurationDays = 120,
                        Price = 6_400_000m,
                        PriorityLevel = 1,
                        MaxBookingsPerMonth = 0,
                        MaxFreezeTimes = 0,
                        MaxFreezeDays = 0,
                        IsAllBranches = true,
                        PlanType = "PT",
                        PtSessions = 20
                    }
                );
                await _context.SaveChangesAsync();
            }

            // Đảm bảo tất cả chi nhánh đều có RoomsJson mặc định nếu chưa có
            var branchesWithoutRooms = await _context.Branches.Where(b => string.IsNullOrEmpty(b.RoomsJson)).ToListAsync();
            foreach (var b in branchesWithoutRooms)
            {
                b.RoomsJson = "[\"Studio A\",\"Studio B\",\"Khu Cardio\",\"Phòng PT Private\"]";
            }
            if (branchesWithoutRooms.Count > 0)
                await _context.SaveChangesAsync();

            // 4. Seed đủ 8 MetricTypes, GymRules, SystemSettings
            var requiredMetrics = new[]
            {
                ("WEIGHT", "Cân nặng", "kg"),
                ("HEIGHT", "Chiều cao", "cm"),
                ("BMI", "Chỉ số BMI", "kg/m2"),
                ("BODY_FAT", "Tỷ lệ mỡ cơ thể", "%"),
                ("MUSCLE_MASS", "Khối lượng cơ", "kg"),
                ("WAIST", "Vòng eo", "cm"),
                ("CHEST", "Vòng ngực", "cm"),
                ("HIPS", "Vòng mông", "cm")
            };
            var existingMetricTypes = await _context.MetricTypes.ToListAsync();
            foreach (var (code, name, unit) in requiredMetrics)
            {
                if (!existingMetricTypes.Any(m => m.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
                {
                    var mt = new MetricType { Code = code, Name = name, Unit = unit, IsActive = true };
                    await _context.MetricTypes.AddAsync(mt);
                    existingMetricTypes.Add(mt);
                }
            }
            await _context.SaveChangesAsync();

            var firstAdminId = await _context.Users
                .Where(u => u.Role == UserRole.Admin)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync();

            if (!await _context.GymRules.AnyAsync())
            {
                await _context.GymRules.AddRangeAsync(
                    new GymRule
                    {
                        BranchId = firstBranch.Id,
                        CreatedBy = firstAdminId,
                        Title = "Trang phục & Giày tập tiêu chuẩn",
                        Content = "Hội viên bắt buộc mang giày thể thao đế mềm và khăn tập cá nhân khi sử dụng khu vực máy tập.",
                        Category = "ATTIRE",
                        IsActive = true
                    },
                    new GymRule
                    {
                        BranchId = firstBranch.Id,
                        CreatedBy = firstAdminId,
                        Title = "Quy định hoàn trả tạ sau khi tập",
                        Content = "Vui lòng tháo bánh tạ và đặt lại đúng kệ sau khi hoàn thành bài tập để đảm bảo an toàn chung.",
                        Category = "SAFETY",
                        IsActive = true
                    },
                    new GymRule
                    {
                        BranchId = null,
                        CreatedBy = firstAdminId,
                        Title = "Quy định hủy lớp nhóm & danh sách chờ (T-8h / T-4h)",
                        Content = "Hội viên cần hủy lớp trước giờ học ít nhất 4 giờ để được hoàn lượt. Danh sách chờ tự động đóng trước giờ học 8 giờ; nếu đến quầy check-in sớm, HLV có thể đôn dự bị tại lớp khi có chỗ trống.",
                        Category = "BOOKING",
                        IsActive = true
                    }
                );
            }

            // Upsert toàn bộ SystemSettings chuẩn theo bảng phân tích & PDF I.9
            var requiredSettings = new[]
            {
                ("CANCEL_DEADLINE_HOURS", "4", "INT", "Số giờ tối thiểu trước giờ học được phép hủy lịch miễn phí (hoàn lượt)"),
                ("WAITLIST_CUTOFF_HOURS", "8", "INT", "Mốc T-8h trước giờ học: đóng danh sách chờ tự động & ngừng tự đôn"),
                ("MAX_WAITLIST_SIZE", "10", "INT", "Số lượng tối đa hội viên trong hàng chờ của 1 buổi học"),
                ("AUTO_CHECKOUT_TIME", "22:30", "STRING", "Giờ tự động check-out hàng ngày cho các lượt chưa quét ra"),
                ("REMINDER_BEFORE_HOURS", "2", "INT", "Số giờ trước buổi học/tập PT để gửi thông báo nhắc lịch"),
                ("PAYMENT_TIMEOUT_MINUTES", "15", "INT", "Thời gian hết hạn giao dịch thanh toán PENDING (phút)"),
                ("EXPIRY_REMINDER_DAYS", "7", "INT", "Số ngày trước hạn gói để nhắc gia hạn"),
                ("LOW_PT_SESSIONS_THRESHOLD", "2", "INT", "Ngưỡng số buổi PT còn lại để nhắc mua thêm"),
                ("PT_CONFIRM_TIMEOUT_HOURS", "4", "INT", "Thời gian tối đa HLV phải xác nhận lịch hẹn PT trước giờ tập"),
                ("CLASS_GENERATE_WEEKS_AHEAD", "4", "INT", "Số tuần tự động sinh trước lịch buổi học (ClassSession)"),
                ("CHURN_THRESHOLD_DAYS", "30", "INT", "Số ngày quá hạn không gia hạn tính là hội viên rời đi")
            };
            var existingSettingKeys = await _context.SystemSettings
                .Where(s => s.BranchId == null || s.BranchId == firstBranch.Id)
                .Select(s => s.SettingKey.ToUpper())
                .ToListAsync();

            foreach (var (key, val, dataType, desc) in requiredSettings)
            {
                if (!existingSettingKeys.Contains(key))
                {
                    await _context.SystemSettings.AddAsync(new SystemSetting
                    {
                        BranchId = null,
                        UpdatedBy = firstAdminId,
                        SettingKey = key,
                        SettingValue = val,
                        DataType = dataType,
                        Description = desc,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
            }

            // 5. Seed Thiết bị mẫu (Equipments), 3 mốc InBody & 1 FreezeRequest mẫu
            if (!await _context.Equipments.AnyAsync())
            {
                var nowUtc = DateTime.UtcNow;
                await _context.Equipments.AddRangeAsync(
                    new Equipment { BranchId = firstBranch.Id, Code = "EQ-CAD-001", Name = "Máy chạy bộ Technogym Run #01", Type = "Cardio", Status = EquipmentStatus.Operational, CreatedAt = nowUtc },
                    new Equipment { BranchId = firstBranch.Id, Code = "EQ-STR-001", Name = "Khung Squat & Deadlift Olympic #01", Type = "Strength", Status = EquipmentStatus.Operational, CreatedAt = nowUtc },
                    new Equipment { BranchId = firstBranch.Id, Code = "EQ-MCH-002", Name = "Giàn kéo xô Cable Crossover #02", Type = "Machine", Status = EquipmentStatus.UnderMaintenance, CreatedAt = nowUtc }
                );
            }

            var demoMember = await _context.Members
                .Include(m => m.User)
                .FirstOrDefaultAsync(m => m.User.Email == "hoivien@dfgym.vn");

            if (demoMember != null && !await _context.BodyMeasurements.AnyAsync(bm => bm.MemberId == demoMember.Id))
            {
                var now = DateTime.UtcNow;
                var map = existingMetricTypes.ToDictionary(t => t.Code.ToUpperInvariant());

                BodyMeasurement MakeMeasurement(DateTime at, bool isInitial, string note, decimal w, decimal h, decimal bmi, decimal fat, decimal muscle, decimal waist, decimal chest, decimal hips)
                {
                    var bm = new BodyMeasurement { MemberId = demoMember.Id, MeasuredAt = at, IsInitial = isInitial, Note = note };
                    void Push(string code, decimal val)
                    {
                        if (map.TryGetValue(code, out var mt))
                            bm.Values.Add(new MeasurementValue { MetricTypeId = mt.Id, Value = val });
                    }
                    Push("WEIGHT", w); Push("HEIGHT", h); Push("BMI", bmi); Push("BODY_FAT", fat);
                    Push("MUSCLE_MASS", muscle); Push("WAIST", waist); Push("CHEST", chest); Push("HIPS", hips);
                    return bm;
                }

                await _context.BodyMeasurements.AddRangeAsync(
                    MakeMeasurement(now.AddDays(-30), true, "Mốc đo ban đầu khi đăng ký tập luyện", 78.5m, 175m, 25.6m, 22.5m, 31.8m, 86m, 95m, 98m),
                    MakeMeasurement(now.AddDays(-14), false, "Kiểm tra giữa kỳ sau 2 tuần tập luyện", 76.6m, 175m, 25.0m, 21.0m, 32.4m, 83.5m, 96m, 97m),
                    MakeMeasurement(now.AddDays(-1), false, "Mốc InBody gần nhất: giảm mỡ tăng cơ tốt", 74.8m, 175m, 24.4m, 19.5m, 33.1m, 81m, 97.5m, 96m)
                );
            }

            if (!await _context.Classes.AnyAsync())
            {
                var trainer = await _context.Trainers
                    .FirstOrDefaultAsync(t => t.BranchId == firstBranch.Id)
                    ?? await _context.Trainers.FirstOrDefaultAsync();
                if (trainer != null)
                {
                    var vnNow = DateTime.UtcNow.AddHours(7);
                    var branchRooms = BranchRoomsHelper.ParseRooms(firstBranch.RoomsJson);
                    var firstRoom = branchRooms.ElementAtOrDefault(0) ?? "Studio A (Yoga/Pilates)";
                    var secondRoom = branchRooms.ElementAtOrDefault(1) ?? firstRoom;
                    var yoga = new GymClass
                    {
                        BranchId = firstBranch.Id,
                        TrainerId = trainer.Id,
                        Name = "Vinyasa Flow Yoga",
                        Room = firstRoom,
                        Capacity = 15,
                        DayOfWeek = (int)vnNow.AddDays(1).DayOfWeek,
                        StartTime = new TimeSpan(18, 0, 0),
                        EndTime = new TimeSpan(19, 0, 0)
                    };
                    var hiit = new GymClass
                    {
                        BranchId = firstBranch.Id,
                        TrainerId = trainer.Id,
                        Name = "HIIT Đốt Mỡ Toàn Thân",
                        Room = secondRoom,
                        Capacity = 12,
                        DayOfWeek = (int)vnNow.AddDays(2).DayOfWeek,
                        StartTime = new TimeSpan(19, 15, 0),
                        EndTime = new TimeSpan(20, 15, 0)
                    };
                    await _context.Classes.AddRangeAsync(yoga, hiit);

                    for (int d = 1; d <= 10; d += 3)
                    {
                        var dateVn = vnNow.Date.AddDays(d);
                        var s1Start = dateVn.AddHours(18).AddHours(-7);
                        await _context.ClassSessions.AddAsync(new ClassSession
                        {
                            ClassId = yoga.Id,
                            TrainerId = trainer.Id,
                            SessionDate = dateVn,
                            StartAt = s1Start,
                            EndAt = s1Start.AddHours(1),
                            Status = "SCHEDULED"
                        });

                        var d2Vn = vnNow.Date.AddDays(d + 1);
                        var s2Start = d2Vn.AddHours(19).AddMinutes(15).AddHours(-7);
                        await _context.ClassSessions.AddAsync(new ClassSession
                        {
                            ClassId = hiit.Id,
                            TrainerId = trainer.Id,
                            SessionDate = d2Vn,
                            StartAt = s2Start,
                            EndAt = s2Start.AddHours(1),
                            Status = "SCHEDULED"
                        });
                    }
                }
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation("Seed dữ liệu mẫu vào AppDbContext hoàn tất thành công.");
        }
    }
}
