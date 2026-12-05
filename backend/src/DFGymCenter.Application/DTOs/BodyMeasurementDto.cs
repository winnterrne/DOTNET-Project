namespace DFGymCenter.Application.DTOs;

public class BodyMeasurementDto
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public DateTime MeasuredAt { get; set; }
    public bool IsInitial { get; set; }
    public string? Note { get; set; }
    public decimal Weight { get; set; }
    public decimal Height { get; set; }
    public decimal Bmi { get; set; }
    public decimal BodyFat { get; set; }
    public decimal MuscleMass { get; set; }
    public decimal Waist { get; set; }
    public decimal Chest { get; set; }
    public decimal Hips { get; set; }
    public Dictionary<string, decimal> Metrics { get; set; } = new();
}

public class CreateBodyMeasurementRequest
{
    public decimal Weight { get; set; }
    public decimal? Height { get; set; }
    public decimal? Bmi { get; set; }
    public decimal? BodyFat { get; set; }
    public decimal? MuscleMass { get; set; }
    public decimal? Waist { get; set; }
    public decimal? Chest { get; set; }
    public decimal? Hips { get; set; }
    public Dictionary<string, decimal>? Values { get; set; }
    public string? Note { get; set; }
    public DateTime? MeasuredAt { get; set; }
}

public class BodyRecompositionDto
{
    public int TotalMeasurements { get; set; }
    public bool HasEnoughData { get; set; }
    public string Status { get; set; } = "INSUFFICIENT_DATA"; // IDEAL_RECOMP | STEADY_FAT_LOSS | MUSCLE_GAIN | PLATEAU | STABLE | INSUFFICIENT_DATA
    public string Headline { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public DateTime? InitialMeasuredAt { get; set; }
    public DateTime? PreviousMeasuredAt { get; set; }
    public DateTime? LatestMeasuredAt { get; set; }
    public decimal? WeightDeltaFromInitial { get; set; }
    public decimal? BodyFatDeltaFromInitial { get; set; }
    public decimal? MuscleMassDeltaFromInitial { get; set; }
    public decimal? WeightDeltaFromPrevious { get; set; }
    public decimal? BodyFatDeltaFromPrevious { get; set; }
    public decimal? MuscleMassDeltaFromPrevious { get; set; }
}
