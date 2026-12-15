using System.Text.Json;
using DFGymCenter.Domain.Entities;
using DFGymCenter.Domain.Exceptions;

namespace DFGymCenter.Application.Common.Helpers;

/// <summary>
/// Tiện ích chuẩn hóa, đọc/ghi và kiểm tra tính hợp lệ của danh sách phòng tập theo từng chi nhánh.
/// </summary>
public static class BranchRoomsHelper
{
    public static IReadOnlyList<string> ParseRooms(string? roomsJson)
    {
        if (string.IsNullOrWhiteSpace(roomsJson))
            return Array.Empty<string>();

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(roomsJson);
            return NormalizeRooms(parsed);
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static string? SerializeRooms(IReadOnlyList<string>? rooms)
    {
        if (rooms == null)
            return null;

        return JsonSerializer.Serialize(NormalizeRooms(rooms));
    }

    public static IReadOnlyList<string> NormalizeRooms(IEnumerable<string>? rooms)
    {
        if (rooms == null)
            return Array.Empty<string>();

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rooms)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var clean = raw.Trim();
            if (seen.Add(clean))
                result.Add(clean);
        }

        return result;
    }

    /// <summary>
    /// Kiểm tra phòng tập yêu cầu có thuộc danh sách phòng đã cấu hình của chi nhánh hay không,
    /// đồng thời trả về tên phòng chuẩn theo cấu hình của chi nhánh đó.
    /// </summary>
    public static string ResolveValidBranchRoom(Branch branch, string? requestedRoom)
    {
        var cleanRoom = requestedRoom?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanRoom))
            throw new ValidationException("Phòng tập không được để trống.");

        var branchRooms = ParseRooms(branch.RoomsJson);
        if (branchRooms.Count == 0)
            throw new ValidationException(
                $"Chi nhánh '{branch.Name}' chưa cấu hình danh sách phòng tập. Vui lòng thêm phòng tập cho chi nhánh trước khi xếp lớp.");

        var matchedRoom = branchRooms.FirstOrDefault(r =>
            r.Equals(cleanRoom, StringComparison.OrdinalIgnoreCase));

        if (matchedRoom == null)
            throw new ValidationException(
                $"Phòng '{cleanRoom}' không thuộc chi nhánh '{branch.Name}'. Các phòng hợp lệ: {string.Join(", ", branchRooms)}.");

        return matchedRoom;
    }
}
