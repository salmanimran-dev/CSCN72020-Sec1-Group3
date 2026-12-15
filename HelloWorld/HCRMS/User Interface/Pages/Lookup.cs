using HCRMS.Core;
using HCRMS.Models;

namespace HCRMS
{
    // Turns stored IDs into the words staff read on screen
    internal static class Lookup
    {
        public static Sensor? FindSensor(AppState state, string roomId, string deviceId)
        {
            Room? room = state.Rooms.FirstOrDefault(r => r.RoomID == roomId);
            return room?.Sensors.FirstOrDefault(s => s.DeviceID == deviceId);
        }

        public static string SensorName(AppState state, string roomId, string deviceId)
        {
            Sensor? sensor = FindSensor(state, roomId, deviceId);
            return sensor != null ? SensorNames.For(sensor) : deviceId;
        }

        public static string Reading(AppState state, string roomId, string deviceId, double? value)
        {
            if (value == null)
                return "No data";
            Sensor? sensor = FindSensor(state, roomId, deviceId);
            string unit = sensor == null ? "" : SensorTile.DisplayUnit(sensor.Unit);
            return $"{value:0.##} {unit}".Trim();
        }

        // Time of day for today, date and time for older records
        public static string When(DateTime time)
        {
            return time.Date == DateTime.Today ? time.ToString("HH:mm:ss") : time.ToString("MMM d  HH:mm:ss");
        }

        // Key words in log descriptions, most important first, with the colour they are shown in
        private static readonly (string Word, Color Colour)[] KeyWords =
        {
            ("Rejected", Theme.Critical), ("Failed", Theme.Critical), ("not allowed", Theme.Critical),
            ("Incorrect access code", Theme.Critical), ("acknowledged", Theme.Action),
            ("Alarm sounding", Theme.Critical), ("Alarm stopped", Theme.Action),
            ("turned on", Theme.Action), ("turned off", Theme.Critical), ("changed to", Theme.Action),
            ("set to", Theme.Action), ("signed in", Theme.Action), ("signed out", Theme.MutedText),
            ("locked", Theme.Warning), ("Monitoring started", Theme.Action), ("Monitoring stopped", Theme.MutedText),
            ("Critical", Theme.Critical), ("Warning", Theme.Warning)
        };

        // A log description with its key word highlighted (for example "HVAC **turned on**.")
        public static TableCell Described(string description)
        {
            foreach ((string word, Color colour) in KeyWords)
            {
                if (description.Contains(word, StringComparison.OrdinalIgnoreCase))
                    return new TableCell(description) { Highlight = word, HighlightColour = colour };
            }
            return new TableCell(description);
        }

        // Date filter shared by Alarm history and Audit logs
        public static readonly string[] DateFilters = { "All dates", "Today", "Last 24 hours", "Last 7 days" };

        public static bool InDateFilter(DateTime time, int filter)
        {
            return filter switch
            {
                1 => time.Date == DateTime.Today,
                2 => time >= DateTime.Now.AddHours(-24),
                3 => time >= DateTime.Now.AddDays(-7),
                _ => true
            };
        }
    }
}
