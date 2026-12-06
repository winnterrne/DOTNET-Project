using System.Text.Json;
using DFGymCenter.Application.Common.Interfaces;
using DFGymCenter.Application.DTOs.Branch;
using DFGymCenter.Application.Services.Interfaces;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace DFGymCenter.Application.Services.Implementations;

/// <summary>
/// Triển khai nghiệp vụ cho Chi nhánh phòng gym (bao gồm danh sách phòng chức năng & xóa/ngưng hoạt động).
/// </summary>
public class BranchService : IBranchService
{
    private readonly IAppDbContext _context;

    public BranchService(IAppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<BranchDto>> GetAllBranchesAsync(CancellationToken cancellationToken = default)
    {
        var branches = await _context.Branches
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);

        return branches.Select(MapToDto).ToList();
    }

    public async Task<BranchDto?> GetBranchByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        return branch == null ? null : MapToDto(branch);
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchDto dto, CancellationToken cancellationToken = default)
    {
        var operatingHours = string.IsNullOrWhiteSpace(dto.OperatingHours) ? "05:30 - 22:00" : dto.OperatingHours.Trim();
        var (openTime, closeTime) = ParseOperatingHours(operatingHours);
        var branch = new Branch
        {
            Name = dto.Name.Trim(),
            District = dto.District.Trim(),
            Address = dto.Address.Trim(),
            PhoneNumber = dto.PhoneNumber.Trim(),
            OperatingHours = operatingHours,
            OpenTime = openTime,
            CloseTime = closeTime,
            RoomsJson = SerializeRooms(dto.Rooms),
            IsActive = true,
            Status = "ACTIVE"
        };

        _context.Branches.Add(branch);
        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(branch);
    }

    public async Task<BranchDto?> UpdateBranchAsync(Guid id, UpdateBranchDto dto, CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (branch == null) return null;

        branch.Name = dto.Name.Trim();
        branch.District = dto.District.Trim();
        branch.Address = dto.Address.Trim();
        branch.PhoneNumber = dto.PhoneNumber.Trim();
        branch.OperatingHours = string.IsNullOrWhiteSpace(dto.OperatingHours) ? branch.OperatingHours : dto.OperatingHours.Trim();
        var (openTime, closeTime) = ParseOperatingHours(branch.OperatingHours);
        branch.OpenTime = openTime;
        branch.CloseTime = closeTime;
        if (dto.Rooms != null)
            branch.RoomsJson = SerializeRooms(dto.Rooms);
        branch.IsActive = dto.IsActive;
        branch.Status = dto.IsActive ? "ACTIVE" : "INACTIVE";
        branch.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(branch);
    }

    public async Task<(bool Deleted, bool Deactivated, string Message)> DeleteBranchAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Không tìm thấy chi nhánh với mã: {id}");

        var hasDependencies =
            await _context.Classes.AnyAsync(c => c.BranchId == id, cancellationToken) ||
            await _context.Memberships.AnyAsync(m => m.BranchId == id, cancellationToken) ||
            await _context.Staff.AnyAsync(s => s.BranchId == id, cancellationToken) ||
            await _context.Trainers.AnyAsync(t => t.BranchId == id, cancellationToken) ||
            await _context.Equipments.AnyAsync(e => e.BranchId == id, cancellationToken) ||
            await _context.Checkins.AnyAsync(c => c.BranchId == id, cancellationToken);

        if (hasDependencies)
        {
            branch.IsActive = false;
            branch.Status = "INACTIVE";
            branch.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            return (false, true, $"Chi nhánh '{branch.Name}' đã phát sinh dữ liệu vận hành nên được chuyển sang ngưng hoạt động.");
        }

        var planBranches = await _context.PlanBranches.Where(pb => pb.BranchId == id).ToListAsync(cancellationToken);
        if (planBranches.Count > 0)
            _context.PlanBranches.RemoveRange(planBranches);

        _context.Branches.Remove(branch);
        await _context.SaveChangesAsync(cancellationToken);
        return (true, false, $"Đã xóa hoàn toàn chi nhánh '{branch.Name}'.");
    }

    private static BranchDto MapToDto(Branch branch) => new(
        branch.Id,
        branch.Name,
        branch.District,
        branch.Address,
        branch.PhoneNumber,
        branch.OperatingHours,
        branch.IsActive,
        ParseRooms(branch.RoomsJson)
    );

    private static (TimeSpan Open, TimeSpan Close) ParseOperatingHours(string? raw)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var parts = raw.Split(['-', '–'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 2 &&
                TimeSpan.TryParse(parts[0], out var open) &&
                TimeSpan.TryParse(parts[1], out var close))
            {
                return (open, close);
            }
        }
        return (new TimeSpan(5, 30, 0), new TimeSpan(22, 0, 0));
    }

    private static string? SerializeRooms(IReadOnlyList<string>? rooms)
    {
        if (rooms == null) return null;
        var clean = rooms
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return JsonSerializer.Serialize(clean);
    }

    private static IReadOnlyList<string> ParseRooms(string? roomsJson)
    {
        if (string.IsNullOrWhiteSpace(roomsJson))
            return Array.Empty<string>();

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(roomsJson);
            return parsed?.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).ToList()
                   ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
