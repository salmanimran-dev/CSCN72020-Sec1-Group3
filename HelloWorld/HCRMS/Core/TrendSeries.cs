using HCRMS.Data;

namespace HCRMS.Core
{
    // One point on a trend graph. Estimated points are only drawn (dashed): they are never
    // saved and never passed to the alarm checks.
    public readonly record struct TrendPoint(DateTime Time, double Value, bool Estimated);

    // A run of points drawn as one line: a solid run of real readings, or a dashed
    // estimated bridge across a period with no valid readings.
    public sealed record TrendRun(bool Estimated, IReadOnlyList<TrendPoint> Points);

    // Turns saved readings into continuous graph lines (FR-06 trend graph).
    // - Readings are sorted by time, and duplicate timestamps keep the last saved value.
    // - Failed, missing (NULL), NaN/infinite and physically impossible values are skipped.
    // - A break longer than MaxGap (the app was closed, or readings were missing) is bridged
    //   from the last valid reading to the next one by time-based linear interpolation, and
    //   marked as estimated. Real readings, including spikes and critical values, are kept as they are.
    public static class TrendSeries
    {
        // Readings are saved every 2 s, so a break of more than three polls means data is missing
        public static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(6);

        public static List<TrendRun> Build(IEnumerable<ReadingRecord> readings, double minValid = double.NegativeInfinity,
                                           double maxValid = double.PositiveInfinity)
        {
            List<TrendPoint> valid = Clean(readings, minValid, maxValid);
            List<TrendRun> runs = new List<TrendRun>();
            List<TrendPoint> current = new List<TrendPoint>();

            for (int i = 0; i < valid.Count; i++)
            {
                if (current.Count > 0 && valid[i].Time - current[^1].Time > MaxGap)
                {
                    TrendPoint last = current[^1];
                    runs.Add(new TrendRun(false, current));
                    runs.Add(new TrendRun(true, new List<TrendPoint>
                    {
                        last with { Estimated = true },
                        valid[i] with { Estimated = true }
                    }));
                    current = new List<TrendPoint>();
                }
                current.Add(valid[i]);
            }
            if (current.Count > 0)
                runs.Add(new TrendRun(false, current));
            return runs;
        }

        // Valid readings only, oldest first, one per timestamp
        public static List<TrendPoint> Clean(IEnumerable<ReadingRecord> readings, double minValid = double.NegativeInfinity,
                                             double maxValid = double.PositiveInfinity)
        {
            // Stable sort keeps the database order for equal times, so the last saved value wins
            List<ReadingRecord> sorted = readings.Where(r => r != null).OrderBy(r => r.Timestamp).ToList();
            List<TrendPoint> points = new List<TrendPoint>(sorted.Count);

            foreach (ReadingRecord reading in sorted)
            {
                if (!IsValid(reading, minValid, maxValid))
                    continue;
                TrendPoint point = new TrendPoint(reading.Timestamp, reading.Value!.Value, false);
                if (points.Count > 0 && points[^1].Time == point.Time)
                    points[^1] = point;
                else
                    points.Add(point);
            }
            return points;
        }

        public static bool IsValid(ReadingRecord reading, double minValid = double.NegativeInfinity,
                                   double maxValid = double.PositiveInfinity)
        {
            return reading.Value.HasValue && double.IsFinite(reading.Value.Value) &&
                   reading.Status != "Failed" &&
                   reading.Value.Value >= minValid && reading.Value.Value <= maxValid;
        }

        // Estimated value at a time between two real readings (time-based linear interpolation)
        public static double Interpolate(TrendPoint a, TrendPoint b, DateTime time)
        {
            double span = (b.Time - a.Time).TotalSeconds;
            if (span <= 0)
                return b.Value;
            double t = Math.Clamp((time - a.Time).TotalSeconds / span, 0, 1);
            return a.Value + (b.Value - a.Value) * t;
        }

        // Physically possible range for a sensor unit; anything outside is a bad reading
        public static (double Min, double Max) PlausibleRange(string unit)
        {
            switch ((unit ?? "").Trim().ToLowerInvariant())
            {
                case "c":
                case "°c":
                case "degc":
                    return (-40, 100);
                case "%":
                case "%rh":
                case "%o2":
                    return (0, 100);
                case "v":
                    return (0, 400);
                case "pa":
                    // Room pressure difference: negative-pressure (isolation) rooms read below zero
                    return (-1000, 1000);
                case "aqi":
                    return (0, 1000);
                case "ppm":
                    return (0, 10000);
                default:
                    return (double.NegativeInfinity, double.PositiveInfinity);
            }
        }
    }
}
