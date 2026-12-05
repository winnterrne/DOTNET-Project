namespace DFGymCenter.Application.DTOs;

public class GenerateNutritionRequest
{
    public string Goal { get; set; } = "FAT_LOSS";
    public string ActivityLevel { get; set; } = "MODERATE";
    public string DietStyle { get; set; } = "EAT_CLEAN";
    public string? DietaryNotes { get; set; }
}

public class NutritionMealItemDto
{
    public string TimeSlot { get; set; } = string.Empty;
    public string MealName { get; set; } = string.Empty;
    public string Dishes { get; set; } = string.Empty;
    public int Calories { get; set; }
    public string Macros { get; set; } = string.Empty;
}

public class NutritionPlanDto
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid? MeasurementId { get; set; }
    public DateTime? MeasuredAt { get; set; }
    public string Goal { get; set; } = string.Empty;
    public string ActivityLevel { get; set; } = string.Empty;
    public string DietStyle { get; set; } = "EAT_CLEAN";
    public string? DietaryNotes { get; set; }
    public int Bmr { get; set; }
    public int Tdee { get; set; }
    public int DailyCalories { get; set; }
    public int ProteinG { get; set; }
    public int CarbG { get; set; }
    public int FatG { get; set; }
    public double WaterLiters { get; set; }
    public string Advice { get; set; } = string.Empty;
    public bool UsedAi { get; set; }
    public string Disclaimer { get; set; } =
        "Thực đơn và thông số dinh dưỡng chỉ mang tính chất tham khảo, không thay thế tư vấn y tế hoặc bác sĩ chuyên khoa.";
    public List<NutritionMealItemDto> Meals { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

public class NutritionContextDto
{
    public bool HasMeasurement { get; set; }
    public Guid? LatestMeasurementId { get; set; }
    public DateTime? MeasuredAt { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? BodyFatPercent { get; set; }
    public decimal? MuscleMassKg { get; set; }
    public decimal? Bmi { get; set; }
    public string? Gender { get; set; }
    public int Age { get; set; }
}
