using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Interfaces;
using DFGymCenter.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Infrastructure.Repositories;

public class BodyMeasurementRepository : GenericRepository<BodyMeasurement>, IBodyMeasurementRepository
{
    public BodyMeasurementRepository(AppDbContext context) : base(context)
    {
    }

    public async Task<BodyMeasurement?> GetLatestWithValuesByMemberIdAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await _context.BodyMeasurements
            .AsNoTracking()
            .Include(b => b.Values)
                .ThenInclude(v => v.MetricType)
            .Where(b => b.MemberId == memberId)
            .OrderByDescending(b => b.MeasuredAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<decimal?> GetLatestMetricValueAsync(
        Guid memberId,
        IEnumerable<string> metricCodes,
        CancellationToken cancellationToken = default)
    {
        var codes = metricCodes
            .Select(c => c.Trim().ToUpperInvariant())
            .Where(c => !string.IsNullOrEmpty(c))
            .Distinct()
            .ToList();

        if (codes.Count == 0)
            return null;

        return await _context.MeasurementValues
            .AsNoTracking()
            .Where(v => v.Measurement.MemberId == memberId
                        && codes.Contains(v.MetricType.Code.ToUpper()))
            .OrderByDescending(v => v.Measurement.MeasuredAt)
            .Select(v => (decimal?)v.Value)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
