using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS.Core
{
    public class ThresholdManager
    {
        private readonly DatabaseManager database;

        public ThresholdManager(DatabaseManager database)
        {
            this.database = database;
        }

        // Defines the supported threshold range for each sensor.
        public static (double Min, double Max) PhysicalRange(Sensor sensor)
        {
            return sensor switch
            {
                TemperatureSensor => (0, 50),
                HumiditySensor => (0, 100),
                OxygenSensor => (0, 100),
                AirQualitySensor => (0, 500),
                PressureSensor => (0, 100),
                SmokeSensor => (0, 1000),
                PowerSensor => (210, 300),
                _ => (0, double.MaxValue)
            };
        }

        // Validates warning and critical thresholds.
        public static string? ValidateThreshold(
            Sensor sensor, double warning, double critical)
        {
            var (min, max) = PhysicalRange(sensor);
            string name = SensorNames.For(sensor);

            // Reject invalid numeric values.
            if (!double.IsFinite(warning) ||
                !double.IsFinite(critical))
                return "Thresholds must be finite numbers.";

            // Check whether thresholds are within the valid range.
            if (warning <= min || warning > max)
                return $"{name}: Warning threshold is outside the valid range.";

            if (critical <= min || critical > max)
                return $"{name}: Critical threshold is outside the valid range.";

            // Warning must occur before critical.
            if (warning >= critical)
                return $"{name}: Warning must be lower than critical.";

            return null;
        }

        // Loads previously saved thresholds from SQLite.
        public void LoadThreshold(Room room, Sensor sensor)
        {
            database.SaveDefaultThreshold(room.RoomID, sensor);

            var saved = database.GetThreshold(
                room.RoomID, sensor.DeviceID);

            if (saved != null &&
                ValidateThreshold(sensor, saved.Value.Warning,
                    saved.Value.Critical) == null)
            {
                sensor.WarningLimit = saved.Value.Warning;
                sensor.CriticalLimit = saved.Value.Critical;
            }
        }

        // Figma redesign - the signed-in staff member (null when no sign-in is in use)
        public UserSession? Session { get; set; }

        // Updates thresholds and saves them to the database.
        public void SetThreshold(Room room, Sensor sensor,
            double warning, double critical)
        {
            // Only administrators may change alarm thresholds
            if (Session != null && !Session.Can(Permission.EditThresholds))
                throw new PermissionDeniedException($"{Session.RoleName} is not allowed to change thresholds.");

            string? error = ValidateThreshold(
                sensor, warning, critical);

            if (error != null)
                throw new ArgumentException(error);

            sensor.WarningLimit = warning;
            sensor.CriticalLimit = critical;

            database.SaveThreshold(room.RoomID,
                sensor.DeviceID, warning, critical);

            // Record the threshold change in the event history.
            database.LogEvent(
                room.RoomID,
                sensor.DeviceID,
                "ThresholdChanged",
                $"{SensorNames.For(sensor)} limits set to warning " +
                $"{warning:0.##} and critical {critical:0.##} {sensor.Unit}.",
                Session?.RoleName ?? "HMI user");
        }
    }
}