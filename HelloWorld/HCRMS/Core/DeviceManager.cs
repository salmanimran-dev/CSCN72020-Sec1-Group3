using HCRMS.Models;

namespace HCRMS.Core
{
    public class DeviceManager
    {
        // Stores all monitored rooms.
        public IReadOnlyList<Room> Rooms { get; }

        public DeviceManager(IEnumerable<Room> rooms)
        {
            Rooms = rooms.ToList();
        }

        // Finds a room using its unique ID.
        public Room? GetRoom(string roomId)
        {
            return Rooms.FirstOrDefault(
                room => room.RoomID == roomId);
        }

        // Finds a sensor within a particular room.
        public Sensor? GetSensor(string roomId, string deviceId)
        {
            return GetRoom(roomId)?.Sensors.FirstOrDefault(
                sensor => sensor.DeviceID == deviceId);
        }

        // Processes a reading and handles invalid sensor values.
        public static void ApplyReading(Sensor sensor, double? value)
        {
            // Missing or invalid readings indicate sensor failure.
            if (value == null || !double.IsFinite(value.Value))
            {
                sensor.CurrentValue = double.NaN;
                sensor.Status = "Failed";
                return;
            }

            // Uses the sensor's own UpdateValue implementation.
            // This preserves PowerSensor's special voltage logic.
            sensor.UpdateValue(value.Value);
        }

        // Updates a sensor using its room and device ID.
        public bool UpdateSensor(
            string roomId, string deviceId, double? value)
        {
            Sensor? sensor = GetSensor(roomId, deviceId);

            // Return false if the sensor does not exist.
            if (sensor == null)
                return false;

            ApplyReading(sensor, value);

            return true;
        }
    }
}