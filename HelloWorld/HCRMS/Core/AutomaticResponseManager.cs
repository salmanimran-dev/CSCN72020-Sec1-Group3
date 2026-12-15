using HCRMS.Models;
using HCRMS.Data;

namespace HCRMS.Core
{
    // P20 - Automatic device responses and sensor failure handling.
    public class AutomaticResponseManager
    {
        private readonly DatabaseManager database;

        // Minimum humidity for the simulation.
        private const double MinimumHumidity = 40.0;

        // Store references to the existing P18 controllers.
        private readonly Dictionary<string, List<Controller>>
            controllers = new();

        public AutomaticResponseManager(DatabaseManager database)
        {
            this.database = database;
        }

        // Register existing room controllers instead of creating duplicates.
        public void AddRoom(Room room)
        {
            if (controllers.ContainsKey(room.RoomID))
                return;

            controllers[room.RoomID] = new List<Controller>
            {
                room.HVAC,
                room.Humidifier,
                room.Dehumidifier,
                room.Ventilation
            };

            // Database registration is already handled by ScadaMonitor.
        }

        // Return the existing controllers belonging to a room.
        public IReadOnlyList<Controller> GetControllers(string roomId)
        {
            if (controllers.TryGetValue(roomId, out var devices))
                return devices;

            return Array.Empty<Controller>();
        }

        // Check whether a sensor has a usable reading.
        private static bool IsValid(Sensor? sensor)
        {
            return sensor != null &&
                   sensor.Status != "Failed" &&
                   double.IsFinite(sensor.CurrentValue);
        }

        // Check whether a sensor requires an automatic response.
        private static bool RequiresResponse(Sensor sensor)
        {
            return IsValid(sensor) &&
                   (sensor.Status == "Warning" ||
                    sensor.Status == "Critical");
        }

        // Track equipment activated by the automatic response system.
        private readonly HashSet<(string RoomID, string DeviceID)>
            automaticDevices = new();

        // Evaluate all sensors in a room.
        public void EvaluateRoom(Room room)
        {
            var temperature = room.Sensors
                .OfType<TemperatureSensor>().FirstOrDefault();

            var humidity = room.Sensors
                .OfType<HumiditySensor>().FirstOrDefault();

            var ventilationSensors = room.Sensors
                .Where(s => s is AirQualitySensor ||
                            s is SmokeSensor)
                .ToList();

            // HVAC automatic response.
            if (temperature != null && IsValid(temperature))
            {
                SetState(
                    room,
                    room.HVAC,
                    RequiresResponse(temperature),
                    "Temperature response");
            }

            // Humidity automatic responses.
            if (humidity != null && IsValid(humidity))
            {
                SetState(
                    room,
                    room.Humidifier,
                    humidity.CurrentValue < MinimumHumidity &&
                    !RequiresResponse(humidity),
                    "Low humidity response");

                SetState(
                    room,
                    room.Dehumidifier,
                    RequiresResponse(humidity),
                    "High humidity response");
            }

            // Either valid sensor can activate ventilation.
            bool ventilationRequired =
                ventilationSensors.Any(RequiresResponse);

            if (ventilationRequired)
            {
                if (room.Ventilation.FanSpeed != 100)
                {
                    room.Ventilation.SetFanSpeed(100);

                    automaticDevices.Add(
                        (room.RoomID, room.Ventilation.DeviceID));

                    LogResponse(
                        room,
                        room.Ventilation,
                        "FanSpeedChange",
                        "Automatic ventilation speed set to 100%.");
                }

                SetState(
                    room,
                    room.Ventilation,
                    true,
                    "Air quality or smoke response");
            }
            else if (ventilationSensors.Count > 0 &&
                     ventilationSensors.All(s => IsValid(s)))
            {
                // Reset ventilation only if P20 activated it.
                var key = (room.RoomID, room.Ventilation.DeviceID);

                if (automaticDevices.Contains(key))
                {
                    if (room.Ventilation.FanSpeed != 0)
                    {
                        room.Ventilation.SetFanSpeed(0);

                        LogResponse(
                            room,
                            room.Ventilation,
                            "FanSpeedChange",
                            "Automatic ventilation speed reset to 0%.");
                    }

                    SetState(
                        room,
                        room.Ventilation,
                        false,
                        "Air quality and smoke normal");
                }
            }

            // Failed sensors retain the previous equipment state.
            // Sensor failure alerts are handled by AlarmManager.
        }

        // Change controller state and record the action.
        private void SetState(
            Room room,
            Controller controller,
            bool turnOn,
            string reason)
        {
            var key = (room.RoomID, controller.DeviceID);

            if (turnOn)
            {
                // Avoid duplicate automatic commands.
                if (controller.IsOn)
                    return;

                controller.TurnOn();
                automaticDevices.Add(key);

                LogResponse(room, controller, "TurnOn", reason);
            }
            else
            {
                // Do not turn off equipment activated manually.
                if (!automaticDevices.Remove(key))
                    return;

                if (!controller.IsOn)
                    return;

                controller.TurnOff();

                LogResponse(room, controller, "TurnOff", reason);
            }
        }

        // Record automatic commands and events as System actions.
        private void LogResponse(
            Room room,
            Controller controller,
            string action,
            string reason)
        {
            database.LogCommand(
                room.RoomID,
                controller.DeviceID,
                action,
                reason,
                "System",
                "Success");

            database.LogEvent(
                room.RoomID,
                controller.DeviceID,
                "AutomaticResponse",
                $"{controller.DeviceID}: {action}. {reason}",
                "System");
        }
    }
}