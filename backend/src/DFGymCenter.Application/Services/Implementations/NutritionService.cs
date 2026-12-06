using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DFGymCenter.Application.Common.Options;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class NutritionService : INutritionService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] WeightCodes = ["WEIGHT", "CAN_NANG"];
    private static readonly string[] HeightCodes = ["HEIGHT", "CHIEU_CAO"];
    private static readonly string[] BodyFatCodes = ["BODY_FAT", "FAT_PERCENT", "TY_LE_MO"];
    private static readonly string[] MuscleCodes = ["MUSCLE_MASS", "LEAN_MASS", "SKELETAL_MUSCLE", "CO_NAC"];

    private readonly IMemberRepository _memberRepository;
    private readonly IBodyMeasurementRepository _measurementRepository;
    private readonly INutritionPlanRepository _nutritionPlanRepository;
    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _geminiOptions;
    private readonly IUnitOfWork _unitOfWork;

    public NutritionService(
        IMemberRepository memberRepository,
        IBodyMeasurementRepository measurementRepository,
        INutritionPlanRepository nutritionPlanRepository,
        HttpClient httpClient,
        GeminiOptions geminiOptions,
        IUnitOfWork unitOfWork)
    {
        _memberRepository = memberRepository;
        _measurementRepository = measurementRepository;
        _nutritionPlanRepository = nutritionPlanRepository;
        _httpClient = httpClient;
        _geminiOptions = geminiOptions;
        _unitOfWork = unitOfWork;
    }

    public async Task<NutritionContextDto> GetNutritionContextAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên.");

        var latest = await _measurementRepository.GetLatestWithValuesByMemberIdAsync(member.Id, cancellationToken);
        return await BuildContextAsync(member, latest, cancellationToken);
    }

    public async Task<IReadOnlyList<NutritionPlanDto>> GetMyNutritionPlansAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên.");

        var plans = await _nutritionPlanRepository.GetByMemberIdAsync(member.Id, cancellationToken);
        return plans.Select(MapToDto).ToList();
    }

    public async Task<NutritionPlanDto> GenerateNutritionPlanAsync(
        Guid userId,
        GenerateNutritionRequest request,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hồ sơ hội viên.");

        var latest = await _measurementRepository.GetLatestWithValuesByMemberIdAsync(member.Id, cancellationToken);
        if (latest == null)
        {
            throw new ValidationException("Bạn cần có ít nhất 1 mốc đo chỉ số cơ thể (InBody) trước khi tạo thực đơn AI.");
        }

        var ctx = await BuildContextAsync(member, latest, cancellationToken);
        if (!ctx.WeightKg.HasValue || ctx.WeightKg.Value <= 0)
        {
            throw new ValidationException("Mốc đo gần nhất chưa có chỉ số cân nặng (WEIGHT). Vui lòng cập nhật chỉ số trước.");
        }

        var weightKg = (double)ctx.WeightKg.Value;
        var heightCm = ctx.HeightCm.HasValue && ctx.HeightCm.Value > 0 ? (double)ctx.HeightCm.Value : 168.0;
        var age = ctx.Age;
        var isFemale = IsFemale(ctx.Gender);

        var goal = NormalizeGoal(request.Goal);
        var activity = NormalizeActivity(request.ActivityLevel);
        var dietStyle = NormalizeDietStyle(request.DietStyle);
        var notes = string.IsNullOrWhiteSpace(request.DietaryNotes) ? null : request.DietaryNotes.Trim();
        if (notes != null && notes.Length > 1000)
            notes = notes[..1000];

        // Mifflin-St Jeor equation
        var bmrRaw = (10.0 * weightKg) + (6.25 * heightCm) - (5.0 * age) + (isFemale ? -161.0 : 5.0);
        var bmr = Math.Max(1000, (int)Math.Round(bmrRaw));
        var activityFactor = activity switch
        {
            "SEDENTARY" => 1.2,
            "LIGHT" => 1.375,
            "MODERATE" => 1.55,
            "ACTIVE" => 1.725,
            "VERY_ACTIVE" => 1.9,
            _ => 1.55
        };
        var tdee = Math.Max(1200, (int)Math.Round(bmrRaw * activityFactor));

        var dailyCalories = goal switch
        {
            "FAT_LOSS" => Math.Max(1200, tdee - 450),
            "MUSCLE_GAIN" => tdee + 350,
            "ENDURANCE" => tdee + 200,
            _ => tdee
        };

        var (pRatio, cRatio, fRatio) = dietStyle switch
        {
            "HIGH_PROTEIN" => (0.35, 0.40, 0.25),
            "LOW_CARB" => (0.30, 0.25, 0.45),
            "VEGETARIAN" => (0.22, 0.53, 0.25),
            _ => (0.30, 0.45, 0.25)
        };

        var proteinG = (int)Math.Round(dailyCalories * pRatio / 4.0);
        var carbG = (int)Math.Round(dailyCalories * cRatio / 4.0);
        var fatG = (int)Math.Round(dailyCalories * fRatio / 9.0);
        var waterLiters = Math.Round(Math.Max(1.8, weightKg * 0.035 + (activityFactor >= 1.55 ? 0.5 : 0.2)), 1);

        var (meals, advice, usedAi) = await GenerateMealsWithGeminiOrFallbackAsync(
            ctx, goal, activity, dietStyle, notes, dailyCalories, proteinG, carbG, fatG, waterLiters, cancellationToken);

        var payload = new StoredSuggestionPayload
        {
            DietStyle = dietStyle,
            Bmr = bmr,
            Tdee = tdee,
            WaterLiters = waterLiters,
            UsedAi = usedAi,
            Advice = advice,
            Meals = meals
        };

        var serialized = SerializeWithinLimit(payload, 2000);

        var entity = new NutritionPlan
        {
            MemberId = member.Id,
            MeasurementId = latest.Id,
            Goal = goal,
            ActivityLevel = activity,
            DietaryNotes = notes,
            DailyCalories = dailyCalories,
            ProteinG = proteinG,
            CarbG = carbG,
            FatG = fatG,
            MealSuggestion = serialized,
            CreatedAt = DateTime.UtcNow
        };

        await _nutritionPlanRepository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        entity.Measurement = latest;
        return MapToDto(entity);
    }

    private async Task<NutritionContextDto> BuildContextAsync(
        Member member,
        BodyMeasurement? latest,
        CancellationToken cancellationToken)
    {
        decimal? weight = ExtractMetric(latest, WeightCodes);
        decimal? height = ExtractMetric(latest, HeightCodes) ?? await _measurementRepository.GetLatestMetricValueAsync(member.Id, HeightCodes, cancellationToken);
        decimal? bodyFat = ExtractMetric(latest, BodyFatCodes);
        decimal? muscle = ExtractMetric(latest, MuscleCodes);

        decimal? bmi = null;
        if (weight.HasValue && height.HasValue && height.Value > 0)
        {
            var hm = height.Value / 100m;
            bmi = Math.Round(weight.Value / (hm * hm), 1);
        }

        var age = 25;
        if (member.DateOfBirth.HasValue)
        {
            var today = DateTime.UtcNow.Date;
            var dob = member.DateOfBirth.Value.Date;
            age = today.Year - dob.Year;
            if (dob > today.AddYears(-age)) age--;
            age = Math.Clamp(age, 14, 90);
        }

        return new NutritionContextDto
        {
            HasMeasurement = latest != null,
            LatestMeasurementId = latest?.Id,
            MeasuredAt = latest?.MeasuredAt,
            WeightKg = weight,
            HeightCm = height,
            BodyFatPercent = bodyFat,
            MuscleMassKg = muscle,
            Bmi = bmi,
            Gender = member.Gender,
            Age = age
        };
    }

    private static decimal? ExtractMetric(BodyMeasurement? measurement, string[] codes)
    {
        if (measurement?.Values == null || measurement.Values.Count == 0)
            return null;

        var val = measurement.Values.FirstOrDefault(v =>
            v.MetricType != null &&
            codes.Contains(v.MetricType.Code.Trim().ToUpperInvariant()));
        return val?.Value;
    }

    private async Task<(List<NutritionMealItemDto> Meals, string Advice, bool UsedAi)> GenerateMealsWithGeminiOrFallbackAsync(
        NutritionContextDto ctx,
        string goal,
        string activity,
        string dietStyle,
        string? notes,
        int dailyCalories,
        int proteinG,
        int carbG,
        int fatG,
        double waterLiters,
        CancellationToken cancellationToken)
    {
        var apiKey = !string.IsNullOrWhiteSpace(_geminiOptions.ApiKey)
            ? _geminiOptions.ApiKey.Trim()
            : Environment.GetEnvironmentVariable("GEMINI_API_KEY")?.Trim();

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                var aiResult = await CallGeminiAsync(
                    apiKey, ctx, goal, activity, dietStyle, notes, dailyCalories, proteinG, carbG, fatG, waterLiters, cancellationToken);
                if (aiResult.Meals.Count > 0)
                    return (aiResult.Meals, aiResult.Advice, true);
            }
            catch
            {
                // Fallback gracefully if Gemini API is unavailable or key is invalid
            }
        }

        return (BuildFallbackMeals(dailyCalories, proteinG, carbG, fatG, dietStyle, notes), BuildFallbackAdvice(goal, dietStyle, waterLiters, notes), false);
    }

    private async Task<(List<NutritionMealItemDto> Meals, string Advice)> CallGeminiAsync(
        string apiKey,
        NutritionContextDto ctx,
        string goal,
        string activity,
        string dietStyle,
        string? notes,
        int dailyCalories,
        int proteinG,
        int carbG,
        int fatG,
        double waterLiters,
        CancellationToken cancellationToken)
    {
        var model = string.IsNullOrWhiteSpace(_geminiOptions.Model) ? "gemini-2.0-flash" : _geminiOptions.Model.Trim();
        var baseUrl = string.IsNullOrWhiteSpace(_geminiOptions.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : _geminiOptions.BaseUrl.TrimEnd('/');

        var url = $"{baseUrl}/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        var prompt =
            $"Hãy thiết kế thực đơn 5 bữa trong ngày bằng tiếng Việt ngắn gọn cho hội viên gym. " +
            $"Chỉ số: cân nặng {ctx.WeightKg}kg, chiều cao {ctx.HeightCm ?? 168}cm, tuổi {ctx.Age}, giới tính {ctx.Gender ?? "Chưa rõ"}, %mỡ {ctx.BodyFatPercent?.ToString() ?? "N/A"}. " +
            $"Mục tiêu: {goal}, vận động: {activity}, phong cách: {dietStyle}. " +
            $"Mục tiêu dinh dưỡng: {dailyCalories} kcal/ngày, Protein {proteinG}g, Carbs {carbG}g, Fat {fatG}g, nước {waterLiters}L. " +
            $"Lưu ý/dị ứng: {(string.IsNullOrWhiteSpace(notes) ? "Không" : notes)}. " +
            "Trả về ĐÚNG JSON object: {\"advice\":\"1 câu khuyên ngắn gọn\",\"meals\":[{\"timeSlot\":\"07:00\",\"mealName\":\"Bữa sáng\",\"dishes\":\"món + định lượng gram/ml\",\"calories\":500,\"macros\":\"35g P / 50g C / 12g F\"}]} gồm đúng 5 phần tử.";

        var body = new
        {
            contents = new[]
            {
                new { parts = new[] { new { text = prompt } } }
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                temperature = 0.5
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

        using var resp = await _httpClient.SendAsync(req, cancellationToken);
        resp.EnsureSuccessStatusCode();

        var json = await resp.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);

        var text = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(text))
            return ([], string.Empty);

        var cleaned = text.Trim();
        if (cleaned.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = cleaned.IndexOf('\n');
            if (firstNewline >= 0) cleaned = cleaned[(firstNewline + 1)..];
            var lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) cleaned = cleaned[..lastFence];
            cleaned = cleaned.Trim();
        }

        var parsed = JsonSerializer.Deserialize<GeminiMealOutput>(cleaned, JsonOpts);
        if (parsed?.Meals == null || parsed.Meals.Count == 0)
            return ([], string.Empty);

        var meals = parsed.Meals
            .Take(5)
            .Select(m => new NutritionMealItemDto
            {
                TimeSlot = Truncate(m.TimeSlot ?? "07:00", 16),
                MealName = Truncate(m.MealName ?? "Bữa ăn", 40),
                Dishes = Truncate(m.Dishes ?? string.Empty, 180),
                Calories = m.Calories > 0 ? m.Calories : Math.Max(150, dailyCalories / 5),
                Macros = Truncate(m.Macros ?? string.Empty, 40)
            })
            .ToList();

        var advice = Truncate(parsed.Advice ?? BuildFallbackAdvice(goal, dietStyle, waterLiters, notes), 220);
        return (meals, advice);
    }

    private static List<NutritionMealItemDto> BuildFallbackMeals(
        int dailyCalories,
        int proteinG,
        int carbG,
        int fatG,
        string dietStyle,
        string? notes)
    {
        var noteHint = string.IsNullOrWhiteSpace(notes) ? string.Empty : $" (tránh: {Truncate(notes, 40)})";
        double[] weights = [0.25, 0.10, 0.30, 0.12, 0.23];

        string FormatMealMacro(int idx)
        {
            if (idx < 4)
            {
                var p = Math.Max(5, (int)Math.Round(proteinG * weights[idx]));
                var c = Math.Max(5, (int)Math.Round(carbG * weights[idx]));
                var f = Math.Max(2, (int)Math.Round(fatG * weights[idx]));
                return $"{p}g P / {c}g C / {f}g F";
            }

            var pUsed = Enumerable.Range(0, 4).Sum(i => Math.Max(5, (int)Math.Round(proteinG * weights[i])));
            var cUsed = Enumerable.Range(0, 4).Sum(i => Math.Max(5, (int)Math.Round(carbG * weights[i])));
            var fUsed = Enumerable.Range(0, 4).Sum(i => Math.Max(2, (int)Math.Round(fatG * weights[i])));
            return $"{Math.Max(5, proteinG - pUsed)}g P / {Math.Max(5, carbG - cUsed)}g C / {Math.Max(2, fatG - fUsed)}g F";
        }

        var b1 = (int)Math.Round(dailyCalories * weights[0]);
        var b2 = (int)Math.Round(dailyCalories * weights[1]);
        var b3 = (int)Math.Round(dailyCalories * weights[2]);
        var b4 = (int)Math.Round(dailyCalories * weights[3]);
        var b5 = Math.Max(200, dailyCalories - (b1 + b2 + b3 + b4));

        if (dietStyle == "VEGETARIAN")
        {
            return
            [
                new() { TimeSlot = "07:00", MealName = "Bữa sáng", Dishes = $"60g yến mạch, 250ml sữa đậu nành, 1 quả chuối{noteHint}", Calories = b1, Macros = FormatMealMacro(0) },
                new() { TimeSlot = "10:00", MealName = "Bữa phụ sáng", Dishes = "150g sữa chua Hy Lạp thực vật, 20g hạt hạnh nhân", Calories = b2, Macros = FormatMealMacro(1) },
                new() { TimeSlot = "12:30", MealName = "Bữa trưa", Dishes = "150g cơm gạo lứt, 180g đậu hũ áp chảo, 200g bông cải xanh", Calories = b3, Macros = FormatMealMacro(2) },
                new() { TimeSlot = "16:30", MealName = "Trước tập", Dishes = "150g khoai lang luộc, 1 muỗng đạm thực vật pha nước", Calories = b4, Macros = FormatMealMacro(3) },
                new() { TimeSlot = "19:30", MealName = "Bữa tối", Dishes = "150g nấm đùi gà + đậu gà hầm, 200g salad dầu ô-liu", Calories = b5, Macros = FormatMealMacro(4) }
            ];
        }

        if (dietStyle == "LOW_CARB")
        {
            return
            [
                new() { TimeSlot = "07:00", MealName = "Bữa sáng", Dishes = $"3 quả trứng ốp la, 1/2 quả bơ, rau xà lách{noteHint}", Calories = b1, Macros = FormatMealMacro(0) },
                new() { TimeSlot = "10:00", MealName = "Bữa phụ sáng", Dishes = "25g hạt óc chó/hạnh nhân, 1 hộp sữa chua không đường", Calories = b2, Macros = FormatMealMacro(1) },
                new() { TimeSlot = "12:30", MealName = "Bữa trưa", Dishes = "200g ức gà nướng thảo mộc, 200g măng tây xào dầu ô-liu", Calories = b3, Macros = FormatMealMacro(2) },
                new() { TimeSlot = "16:30", MealName = "Trước tập", Dishes = "1 muỗng Whey Protein, 1 quả táo xanh nhỏ", Calories = b4, Macros = FormatMealMacro(3) },
                new() { TimeSlot = "19:30", MealName = "Bữa tối", Dishes = "180g cá hồi áp chảo, 200g súp lơ hấp & salad dưa leo", Calories = b5, Macros = FormatMealMacro(4) }
            ];
        }

        return
        [
            new() { TimeSlot = "07:00", MealName = "Bữa sáng", Dishes = $"2 trứng ốp la + 2 lòng trắng, 2 lát bánh mì đen, 1 quả chuối{noteHint}", Calories = b1, Macros = FormatMealMacro(0) },
            new() { TimeSlot = "10:00", MealName = "Bữa phụ sáng", Dishes = "1 hộp sữa chua Hy Lạp ít đường, 15g hạt hạnh nhân", Calories = b2, Macros = FormatMealMacro(1) },
            new() { TimeSlot = "12:30", MealName = "Bữa trưa", Dishes = "180g ức gà áp chảo, 150g cơm gạo lứt, 200g rau củ luộc", Calories = b3, Macros = FormatMealMacro(2) },
            new() { TimeSlot = "16:30", MealName = "Trước tập", Dishes = "150g khoai lang luộc, 1 muỗng Whey Protein pha nước", Calories = b4, Macros = FormatMealMacro(3) },
            new() { TimeSlot = "19:30", MealName = "Bữa tối", Dishes = "170g cá basa/cá hồi hấp gừng, 100g gạo lứt, 200g salad trộn", Calories = b5, Macros = FormatMealMacro(4) }
        ];
    }

    private static string BuildFallbackAdvice(string goal, string dietStyle, double waterLiters, string? notes)
    {
        var goalText = goal switch
        {
            "FAT_LOSS" => "duy trì thâm hụt calo ổn định và ưu tiên đạm nạc để giữ cơ",
            "MUSCLE_GAIN" => "nạp đủ đạm sau tập trong 60 phút và tăng dần mức tạ",
            "ENDURANCE" => "bổ sung tinh bột phức trước buổi tập sức bền",
            _ => "giữ nhịp ăn uống cân bằng đúng khung giờ"
        };
        var extra = string.IsNullOrWhiteSpace(notes) ? string.Empty : $" Đã lưu ý kiêng: {Truncate(notes, 50)}.";
        return $"Theo phong cách {dietStyle}, hãy uống tối thiểu {waterLiters:0.0}L nước/ngày, {goalText}.{extra}";
    }

    private NutritionPlanDto MapToDto(NutritionPlan entity)
    {
        StoredSuggestionPayload? payload = null;
        if (!string.IsNullOrWhiteSpace(entity.MealSuggestion))
        {
            try
            {
                payload = JsonSerializer.Deserialize<StoredSuggestionPayload>(entity.MealSuggestion, JsonOpts);
            }
            catch
            {
                payload = null;
            }
        }

        return new NutritionPlanDto
        {
            Id = entity.Id,
            MemberId = entity.MemberId,
            MeasurementId = entity.MeasurementId,
            MeasuredAt = SchedulingHelpers.Utc(entity.Measurement?.MeasuredAt),
            Goal = entity.Goal,
            ActivityLevel = entity.ActivityLevel,
            DietStyle = payload?.DietStyle ?? "EAT_CLEAN",
            DietaryNotes = entity.DietaryNotes,
            Bmr = payload?.Bmr ?? 0,
            Tdee = payload?.Tdee ?? 0,
            DailyCalories = entity.DailyCalories,
            ProteinG = entity.ProteinG,
            CarbG = entity.CarbG,
            FatG = entity.FatG,
            WaterLiters = payload?.WaterLiters ?? 2.5,
            Advice = payload?.Advice ?? (entity.MealSuggestion ?? string.Empty),
            UsedAi = payload?.UsedAi ?? false,
            Meals = payload?.Meals ?? [],
            CreatedAt = SchedulingHelpers.Utc(entity.CreatedAt)
        };
    }

    private static string SerializeWithinLimit(StoredSuggestionPayload payload, int maxLen)
    {
        var json = JsonSerializer.Serialize(payload, JsonOpts);
        if (json.Length <= maxLen) return json;

        payload.Advice = Truncate(payload.Advice, 100);
        foreach (var meal in payload.Meals)
            meal.Dishes = Truncate(meal.Dishes, 100);

        json = JsonSerializer.Serialize(payload, JsonOpts);
        if (json.Length <= maxLen) return json;

        payload.Advice = Truncate(payload.Advice, 50);
        foreach (var meal in payload.Meals)
            meal.Dishes = Truncate(meal.Dishes, 55);

        json = JsonSerializer.Serialize(payload, JsonOpts);
        if (json.Length <= maxLen) return json;

        payload.Advice = string.Empty;
        foreach (var meal in payload.Meals)
        {
            meal.Dishes = Truncate(meal.Dishes, 30);
            meal.Macros = string.Empty;
        }

        return JsonSerializer.Serialize(payload, JsonOpts);
    }

    private static string NormalizeGoal(string? goal) => (goal ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "FAT_LOSS" or "CUT" or "GIAM_MO" => "FAT_LOSS",
        "MUSCLE_GAIN" or "BULK" or "TANG_CO" => "MUSCLE_GAIN",
        "ENDURANCE" or "SUC_BEN" => "ENDURANCE",
        _ => "MAINTAIN"
    };

    private static string NormalizeActivity(string? activity) => (activity ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "SEDENTARY" or "LIGHT" or "MODERATE" or "ACTIVE" or "VERY_ACTIVE" => activity!.Trim().ToUpperInvariant(),
        _ => "MODERATE"
    };

    private static string NormalizeDietStyle(string? style) => (style ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "HIGH_PROTEIN" or "EAT_CLEAN" or "LOW_CARB" or "VEGETARIAN" => style!.Trim().ToUpperInvariant(),
        _ => "EAT_CLEAN"
    };

    private static bool IsFemale(string? gender)
    {
        var g = (gender ?? string.Empty).Trim().ToLowerInvariant();
        return g is "female" or "nữ" or "nu" or "f";
    }

    private static string Truncate(string s, int max) =>
        s.Length <= max ? s : s[..Math.Max(0, max - 3)] + "...";

    private sealed class StoredSuggestionPayload
    {
        public string DietStyle { get; set; } = "EAT_CLEAN";
        public int Bmr { get; set; }
        public int Tdee { get; set; }
        public double WaterLiters { get; set; }
        public bool UsedAi { get; set; }
        public string Advice { get; set; } = string.Empty;
        public List<NutritionMealItemDto> Meals { get; set; } = [];
    }

    private sealed class GeminiMealOutput
    {
        public string? Advice { get; set; }
        public List<NutritionMealItemDto>? Meals { get; set; }
    }
}
