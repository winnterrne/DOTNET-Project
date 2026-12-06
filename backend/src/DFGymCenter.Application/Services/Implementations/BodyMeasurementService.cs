using System.Data;
using DFGymCenter.Application.DTOs;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using DFGymCenter.Domain.Interfaces;

namespace DFGymCenter.Application.Services.Implementations;

public class BodyMeasurementService : IBodyMeasurementService
{
    private readonly IBodyMeasurementRepository _bodyMeasurementRepository;
    private readonly IMetricTypeRepository _metricTypeRepository;
    private readonly IMemberRepository _memberRepository;
    private readonly IUnitOfWork _unitOfWork;

    public BodyMeasurementService(
        IBodyMeasurementRepository bodyMeasurementRepository,
        IMetricTypeRepository metricTypeRepository,
        IMemberRepository memberRepository,
        IUnitOfWork unitOfWork)
    {
        _bodyMeasurementRepository = bodyMeasurementRepository;
        _metricTypeRepository = metricTypeRepository;
        _memberRepository = memberRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<BodyMeasurementDto>> GetMemberMeasurementsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken);
        if (member == null)
            return Enumerable.Empty<BodyMeasurementDto>();

        var measurements = await _bodyMeasurementRepository.GetByMemberIdWithValuesAsync(member.Id, cancellationToken);
        return measurements.Select(MapToDto);
    }

    public async Task<BodyMeasurementDto> CreateMeasurementAsync(
        Guid userId,
        CreateBodyMeasurementRequest request,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, ct)
                ?? throw new NotFoundException("Không tìm thấy thông tin hội viên.");

            var metricTypes = await _metricTypeRepository.GetActiveOrderedAsync(ct);
            var nowUtc = DateTime.UtcNow;
            var existingMeasurements = await _bodyMeasurementRepository.GetByMemberIdWithValuesAsync(member.Id, ct);

            var measuredAtUtc = SchedulingHelpers.Utc(request.MeasuredAt ?? nowUtc);
            if (request.MeasuredAt.HasValue && measuredAtUtc.TimeOfDay == TimeSpan.Zero && measuredAtUtc.Date == nowUtc.Date)
            {
                measuredAtUtc = nowUtc;
            }

            // Bảo đảm nhiều lần đo trong cùng một ngày luôn có thứ tự thời gian tăng dần
            var sameDayMax = existingMeasurements
                .Where(m => SchedulingHelpers.Utc(m.MeasuredAt).Date == measuredAtUtc.Date)
                .Select(m => (DateTime?)SchedulingHelpers.Utc(m.MeasuredAt))
                .Max();
            if (sameDayMax.HasValue && measuredAtUtc <= sameDayMax.Value)
            {
                measuredAtUtc = sameDayMax.Value.AddSeconds(1);
            }

            var isFirst = existingMeasurements.Count == 0
                || measuredAtUtc < existingMeasurements.Min(m => SchedulingHelpers.Utc(m.MeasuredAt));

            if (isFirst && existingMeasurements.Count > 0)
            {
                var oldInitials = await _bodyMeasurementRepository.GetInitialMeasurementsByMemberIdAsync(member.Id, ct);
                foreach (var old in oldInitials)
                {
                    old.IsInitial = false;
                }
            }

            var effectiveHeight = request.Height.HasValue && request.Height.Value > 0
                ? request.Height
                : await _bodyMeasurementRepository.GetLatestMetricValueAsync(member.Id, ["HEIGHT", "CHIEU_CAO"], ct);

            var calculatedBmi = request.Bmi ?? (effectiveHeight.HasValue && effectiveHeight.Value > 0 && request.Weight > 0
                ? Math.Round(request.Weight / (effectiveHeight.Value / 100m * (effectiveHeight.Value / 100m)), 1)
                : null);

            var measurement = new BodyMeasurement
            {
                MemberId = member.Id,
                MeasuredAt = measuredAtUtc,
                IsInitial = isFirst,
                Note = request.Note
            };

            var addedMetricTypeIds = new HashSet<Guid>();
            void AddValue(string code, decimal? val)
            {
                if (!val.HasValue) return;
                var mt = metricTypes.FirstOrDefault(t => t.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
                if (mt != null && addedMetricTypeIds.Add(mt.Id))
                {
                    measurement.Values.Add(new MeasurementValue
                    {
                        MeasurementId = measurement.Id,
                        MetricTypeId = mt.Id,
                        Value = val.Value
                    });
                }
            }

            AddValue("WEIGHT", request.Weight);
            AddValue("HEIGHT", effectiveHeight);
            AddValue("BMI", calculatedBmi);
            AddValue("BODY_FAT", request.BodyFat);
            AddValue("MUSCLE_MASS", request.MuscleMass);
            AddValue("WAIST", request.Waist);
            AddValue("CHEST", request.Chest);
            AddValue("HIPS", request.Hips);

            if (request.Values != null)
            {
                foreach (var kv in request.Values)
                {
                    AddValue(kv.Key, kv.Value);
                }
            }

            await _bodyMeasurementRepository.AddAsync(measurement, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var saved = await _bodyMeasurementRepository.GetByIdWithValuesAsync(measurement.Id, ct) ?? measurement;
            return MapToDto(saved);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public async Task DeleteMeasurementAsync(
        Guid userId,
        Guid measurementId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy thông tin hội viên.");

        var measurement = await _bodyMeasurementRepository.GetByIdAndMemberIdAsync(measurementId, member.Id, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy mốc đo chỉ số cơ thể.");

        if (measurement.IsInitial)
            throw new ValidationException("Không thể xóa mốc chỉ số cơ thể ban đầu (được giữ cố định để làm chuẩn so sánh tiến độ).");

        _bodyMeasurementRepository.Delete(measurement);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<BodyRecompositionDto> GetBodyRecompositionAnalysisAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = await _memberRepository.GetByUserIdWithUserAsync(userId, asNoTracking: true, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy thông tin hội viên.");

        var list = (await _bodyMeasurementRepository.GetByMemberIdWithValuesAsync(member.Id, cancellationToken))
            .OrderBy(m => m.MeasuredAt)
            .ThenBy(m => m.Id)
            .Select(MapToDto)
            .ToList();

        if (list.Count < 2)
        {
            return new BodyRecompositionDto
            {
                TotalMeasurements = list.Count,
                HasEnoughData = false,
                Status = "INSUFFICIENT_DATA",
                Headline = "Chưa đủ dữ liệu phân tích Body Recomposition",
                Summary = list.Count == 0
                    ? "Bạn chưa ghi nhận mốc đo chỉ số cơ thể nào."
                    : "Hiện mới có 1 mốc đo khởi tạo. Cần thêm ít nhất 1 lần đo mới để so sánh tiến độ.",
                Recommendation = "Hãy cập nhật chỉ số cơ thể định kỳ mỗi 2–4 tuần để hệ thống phân tích chính xác xu hướng giảm mỡ và tăng cơ.",
                InitialMeasuredAt = list.FirstOrDefault()?.MeasuredAt,
                LatestMeasuredAt = list.LastOrDefault()?.MeasuredAt
            };
        }

        var initial = list[0];
        var previous = list[^2];
        var latest = list[^1];

        var wInit = Math.Round(latest.Weight - initial.Weight, 2);
        decimal? fInit = initial.BodyFat > 0 && latest.BodyFat > 0 ? Math.Round(latest.BodyFat - initial.BodyFat, 2) : null;
        decimal? mInit = initial.MuscleMass > 0 && latest.MuscleMass > 0 ? Math.Round(latest.MuscleMass - initial.MuscleMass, 2) : null;

        var wPrev = Math.Round(latest.Weight - previous.Weight, 2);
        decimal? fPrev = previous.BodyFat > 0 && latest.BodyFat > 0 ? Math.Round(latest.BodyFat - previous.BodyFat, 2) : null;
        decimal? mPrev = previous.MuscleMass > 0 && latest.MuscleMass > 0 ? Math.Round(latest.MuscleMass - previous.MuscleMass, 2) : null;

        var (status, headline, summary, recommendation) = EvaluateRecomposition(
            wInit, fInit, mInit, wPrev, fPrev, mPrev);

        return new BodyRecompositionDto
        {
            TotalMeasurements = list.Count,
            HasEnoughData = true,
            Status = status,
            Headline = headline,
            Summary = summary,
            Recommendation = recommendation,
            InitialMeasuredAt = initial.MeasuredAt,
            PreviousMeasuredAt = previous.MeasuredAt,
            LatestMeasuredAt = latest.MeasuredAt,
            WeightDeltaFromInitial = wInit,
            BodyFatDeltaFromInitial = fInit,
            MuscleMassDeltaFromInitial = mInit,
            WeightDeltaFromPrevious = wPrev,
            BodyFatDeltaFromPrevious = fPrev,
            MuscleMassDeltaFromPrevious = mPrev
        };
    }

    public async Task<IEnumerable<MetricTypeDto>> GetMetricTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var list = includeInactive
            ? await _metricTypeRepository.GetAllOrderedAsync(cancellationToken)
            : await _metricTypeRepository.GetActiveOrderedAsync(cancellationToken);
        return list.Select(MapMetricType);
    }

    public async Task<MetricTypeDto> CreateMetricTypeAsync(
        CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("Mã chỉ số (Code) và Tên chỉ số (Name) không được để trống.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var existing = (await _metricTypeRepository.GetAllAsync(cancellationToken))
            .FirstOrDefault(m => m.Code.Equals(normalizedCode, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
            throw new ValidationException($"Mã chỉ số '{normalizedCode}' đã tồn tại.");

        var metricType = new MetricType
        {
            Code = normalizedCode,
            Name = request.Name.Trim(),
            Unit = request.Unit?.Trim() ?? string.Empty,
            IsActive = request.IsActive
        };

        await _metricTypeRepository.AddAsync(metricType, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapMetricType(metricType);
    }

    private static readonly HashSet<string> CoreMetricCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "WEIGHT", "HEIGHT", "BMI", "BODY_FAT", "MUSCLE_MASS"
    };

    public async Task<MetricTypeDto> UpdateMetricTypeAsync(
        Guid id,
        CreateUpdateMetricTypeRequest request,
        CancellationToken cancellationToken = default)
    {
        var metricType = await _metricTypeRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy loại chỉ số với mã: {id}");

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            var normalizedCode = request.Code.Trim().ToUpperInvariant();
            var all = await _metricTypeRepository.GetAllAsync(cancellationToken);
            if (all.Any(m => m.Id != id && m.Code.Equals(normalizedCode, StringComparison.OrdinalIgnoreCase)))
                throw new ValidationException($"Mã chỉ số '{normalizedCode}' đã tồn tại.");

            if (CoreMetricCodes.Contains(metricType.Code) && !normalizedCode.Equals(metricType.Code, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException($"Không thể đổi mã chỉ số cốt lõi '{metricType.Code}'.");

            metricType.Code = normalizedCode;
        }

        if (!request.IsActive && CoreMetricCodes.Contains(metricType.Code))
            throw new ValidationException($"Không thể vô hiệu hóa chỉ số cốt lõi '{metricType.Code}'.");

        if (!string.IsNullOrWhiteSpace(request.Name))
            metricType.Name = request.Name.Trim();
        if (request.Unit != null)
            metricType.Unit = request.Unit.Trim();
        metricType.IsActive = request.IsActive;

        _metricTypeRepository.Update(metricType);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapMetricType(metricType);
    }

    private static (string Status, string Headline, string Summary, string Recommendation) EvaluateRecomposition(
        decimal wInit,
        decimal? fInit,
        decimal? mInit,
        decimal wPrev,
        decimal? fPrev,
        decimal? mPrev)
    {
        if (fInit.HasValue && mInit.HasValue)
        {
            if (fInit.Value <= -0.3m && mInit.Value >= 0.2m)
            {
                return (
                    "IDEAL_RECOMP",
                    "Body Recomposition lý tưởng (Giảm mỡ & Tăng cơ)",
                    $"So với mốc ban đầu, tỷ lệ mỡ giảm {Math.Abs(fInit.Value):0.##}% và khối lượng cơ tăng +{mInit.Value:0.##} kg (cân nặng thay đổi {wInit:+0.##;-0.##;0} kg).",
                    "Bạn đang tái cấu trúc cơ thể rất hiệu quả! Hãy duy trì mức đạm cao (~1.8–2.2g/kg) và giữ lịch tập kháng lực + cardio nhẹ như hiện tại."
                );
            }

            if (fInit.Value <= -0.3m && mInit.Value > -0.3m)
            {
                return (
                    "STEADY_FAT_LOSS",
                    "Giảm mỡ ổn định & Bảo toàn khối cơ",
                    $"Tỷ lệ mỡ giảm {Math.Abs(fInit.Value):0.##}% trong khi khối lượng cơ gần như giữ nguyên ({mInit.Value:+0.##;-0.##;0} kg).",
                    "Xu hướng giảm mỡ tốt mà không mất cơ. Tiếp tục thâm hụt 300–400 kcal/ngày và ưu tiên bài tập đa khớp."
                );
            }

            if (mInit.Value >= 0.3m)
            {
                return (
                    "MUSCLE_GAIN",
                    "Tăng trưởng khối cơ bắp tích cực",
                    $"Khối lượng cơ tăng +{mInit.Value:0.##} kg so với mốc khởi tạo (biến động mỡ cơ thể {fInit.Value:+0.##;-0.##;0}%).",
                    fInit.Value > 0.8m
                        ? "Cơ tăng tốt nhưng mỡ cũng tăng nhẹ; cân nhắc giảm ~150–200 kcal tinh bột vào ngày không tập."
                        : "Đà tăng cơ nạc rất sạch! Giữ nguyên giáo án progressive overload và giấc ngủ ≥ 7 tiếng."
                );
            }
        }

        var hasFlatPrevComp = (!fPrev.HasValue || Math.Abs(fPrev.Value) <= 0.25m)
            && (!mPrev.HasValue || Math.Abs(mPrev.Value) <= 0.25m);
        if (hasFlatPrevComp && Math.Abs(wPrev) <= 0.4m && Math.Abs(wInit) < 0.5m)
        {
            var prevDetail = fPrev.HasValue && mPrev.HasValue
                ? $"Giữa 2 lần đo gần nhất, mỡ ({fPrev.Value:+0.##;-0.##;0}%), cơ ({mPrev.Value:+0.##;-0.##;0} kg) và cân nặng ({wPrev:+0.##;-0.##;0} kg) gần như đi ngang."
                : $"Giữa 2 lần đo gần nhất, cân nặng ({wPrev:+0.##;-0.##;0} kg) hầu như không thay đổi.";
            return (
                "PLATEAU",
                "Cơ thể đang chững tiến độ (Plateau)",
                prevDetail,
                "Hãy điều chỉnh nhẹ lượng calo hàng ngày (±200 kcal tùy mục tiêu), đổi biến thể bài tập hoặc đặt lịch 1 buổi đánh giá cùng PT."
            );
        }

        if (wInit <= -0.5m)
        {
            return (
                "STEADY_FAT_LOSS",
                "Đang giảm cân theo xu hướng tốt",
                $"Cân nặng giảm {Math.Abs(wInit):0.##} kg so với mốc ban đầu (lần đo gần nhất: {wPrev:+0.##;-0.##;0} kg).",
                "Hãy đo thêm % Mỡ và Khối cơ ở lần cân InBody tiếp theo để đảm bảo cân nặng giảm chủ yếu đến từ mỡ thừa."
            );
        }

        if (wInit >= 0.5m)
        {
            return (
                "MUSCLE_GAIN",
                "Đang trong pha tăng cân / tích lũy",
                $"Cân nặng tăng +{wInit:0.##} kg so với mốc ban đầu (lần đo gần nhất: {wPrev:+0.##;-0.##;0} kg).",
                "Theo dõi thêm % Mỡ và số đo vòng eo để kiểm soát chất lượng tăng cân (Lean Bulk)."
            );
        }

        var stableParts = new List<string> { $"Cân nặng {wInit:+0.##;-0.##;0} kg" };
        if (fInit.HasValue) stableParts.Add($"Mỡ {fInit.Value:+0.##;-0.##;0}%");
        if (mInit.HasValue) stableParts.Add($"Cơ {mInit.Value:+0.##;-0.##;0} kg");

        return (
            "STABLE",
            "Các chỉ số cơ thể đang ổn định",
            $"Biến động tổng thể so với mốc đầu: {string.Join(", ", stableParts)}.",
            "Duy trì đều đặn ≥ 3–4 buổi tập mỗi tuần và kết hợp Thực đơn AI 5 bữa để tối ưu mục tiêu Body Recomposition."
        );
    }

    private static MetricTypeDto MapMetricType(MetricType m) => new()
    {
        Id = m.Id,
        Code = m.Code,
        Name = m.Name,
        Unit = m.Unit,
        IsActive = m.IsActive
    };

    private static BodyMeasurementDto MapToDto(BodyMeasurement m)
    {
        var dict = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in m.Values)
        {
            if (v.MetricType != null)
            {
                dict[v.MetricType.Code] = v.Value;
            }
        }

        dict.TryGetValue("WEIGHT", out var w);
        dict.TryGetValue("HEIGHT", out var h);
        dict.TryGetValue("BMI", out var bmi);
        dict.TryGetValue("BODY_FAT", out var fat);
        dict.TryGetValue("MUSCLE_MASS", out var muscle);
        dict.TryGetValue("WAIST", out var waist);
        dict.TryGetValue("CHEST", out var chest);
        dict.TryGetValue("HIPS", out var hips);

        return new BodyMeasurementDto
        {
            Id = m.Id,
            MemberId = m.MemberId,
            MeasuredAt = SchedulingHelpers.Utc(m.MeasuredAt),
            IsInitial = m.IsInitial,
            Note = m.Note,
            Weight = w,
            Height = h,
            Bmi = bmi,
            BodyFat = fat,
            MuscleMass = muscle,
            Waist = waist,
            Chest = chest,
            Hips = hips,
            Metrics = dict
        };
    }
}
