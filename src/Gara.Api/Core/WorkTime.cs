using Gara.Api.Data;

namespace Gara.Api.Core;

/// <summary>Tính phút theo giờ làm việc của chi nhánh.</summary>
public static class WorkTime
{
    private static IEnumerable<(DateTimeOffset From, DateTimeOffset To)> Spans(Branch b, DateOnly d)
    {
        if (b.BreakTo > b.BreakFrom && b.BreakFrom > b.Open && b.BreakTo < b.Close) { yield return (d.At(b.Open), d.At(b.BreakFrom)); yield return (d.At(b.BreakTo), d.At(b.Close)); }
        else yield return (d.At(b.Open), d.At(b.Close));
    }
    /// <summary>Phút của một lượt bấm giờ. Nghỉ trưa nằm trọn trong lượt thì trừ ra; làm ngoài giờ vẫn tính đủ.</summary>
    public static int Logged(Branch b, DateTimeOffset from, DateTimeOffset to)
    {
        var minutes = (to - from).TotalMinutes;
        var d = DateOnly.FromDateTime(from.Local());
        if (b.BreakTo > b.BreakFrom && from <= d.At(b.BreakFrom) && to >= d.At(b.BreakTo)) minutes -= (b.BreakTo - b.BreakFrom).TotalMinutes;
        return (int)Math.Max(0, Math.Round(minutes, MidpointRounding.AwayFromZero));
    }
    /// <summary>Số phút trong giờ mở cửa giữa hai mốc, dùng để đo thời gian xe chờ.</summary>
    public static int Between(Branch b, DateTimeOffset from, DateTimeOffset to)
    {
        double sum = 0;
        for (var d = DateOnly.FromDateTime(from.Local()); d <= DateOnly.FromDateTime(to.Local()); d = d.AddDays(1))
            foreach (var (a, z) in Spans(b, d)) sum += Math.Max(0, ((to < z ? to : z) - (from > a ? from : a)).TotalMinutes);
        return (int)Math.Round(sum);
    }
    /// <summary>Mốc xong nếu cần thêm từng ấy phút làm việc, bỏ qua giờ nghỉ và giờ đóng cửa.</summary>
    public static DateTimeOffset Add(Branch b, DateTimeOffset from, double minutes)
    {
        if (minutes <= 0) return from;
        for (var d = DateOnly.FromDateTime(from.Local()); ; d = d.AddDays(1))
            foreach (var (a, z) in Spans(b, d))
            {
                var s = from > a ? from : a;
                if (s >= z) continue;
                var room = (z - s).TotalMinutes;
                if (minutes <= room) return s.AddMinutes(minutes);
                minutes -= room;
            }
    }
}
