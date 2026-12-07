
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

        // Each room has its own controllers.
        private readonly Dictionary<string, List<Controller>>
            controllers = new();

        public AutomaticResponseManager(DatabaseManager database)
        {
            this.database = database;
        }

        // Create and register controllers for each room.
        public void AddRoom(Room room)
        {
            if (controllers.ContainsKey(room.RoomID))
                return;

            controllers[room.RoomID] = new List<Controller>
            {
                new HVACController("HVAC-01"),
                new HumidifierController("HMD-01"),
                new DehumidifierController("DHMD-01"),
                new VentilationFanController("FAN-01")
            };

            // Register equipment in the database.
            foreach (Controller controller in controllers[room.RoomID])
            {
                database.SaveDevice(
                    room.RoomID,
                    controller.DeviceID,
                    controller.GetType().Name,
                    null);
            }
        }

        // Return the controllers belonging to a room.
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

        // Check whether a sensor requires a response.
        private static bool RequiresResponse(Sensor sensor)
        {
            return IsValid(sensor) &&
                   (sensor.Status == "Warning" ||
                    sensor.Status == "Critical");
        }

        // Evaluate all sensors in a room.
        public void EvaluateRoom(Room room)
        {
            var devices = GetControllers(room.RoomID);

            var temperature = room.Sensors
                .OfType<TemperatureSensor>().FirstOrDefault();

            var humidity = room.Sensors
                .OfType<HumiditySensor>().FirstOrDefault();

            var ventilationSensors = room.Sensors
                .Where(s => s is AirQualitySensor ||
                            s is SmokeSensor)
                .ToList();

            foreach (Controller controller in devices)
            {
                switch (controller)
                {
                    case HVACController hvac:

                        // Retain the previous state if the sensor fails.
                        if (temperature != null && IsValid(temperature))
                        {
                            SetState(room, hvac,
                                RequiresResponse(temperature),
                                "Temperature response");
                        }

                        break;

                    case HumidifierController humidifier:

                        // Increase humidity when it is too low.
                        if (humidity != null && IsValid(humidity))
                        {
                            SetState(room, humidifier,
                                humidity.CurrentValue < MinimumHumidity &&
                                !RequiresResponse(humidity),
                                "Low humidity response");
                        }

                        break;

                    case DehumidifierController dehumidifier:

                        // Reduce humidity when it is too high.
                        if (humidity != null && IsValid(humidity))
                        {
                            SetState(room, dehumidifier,
                                RequiresResponse(humidity),
                                "High humidity response");
                        }

                        break;

                    case VentilationFanController fan:

                        // Either valid sensor can activate ventilation.
                        bool ventilationRequired =
                            ventilationSensors.Any(RequiresResponse);

                        if (ventilationRequired)
                        {
                            fan.SetFanSpeed(100);

                            SetState(room, fan, true,
                                "Air quality or smoke response");
                        }
                        else if (ventilationSensors.Count > 0 &&
                                 ventilationSensors.All(s => IsValid(s)))
                        {
                            // Turn off only when all related
                            // sensors have valid normal readings.
                            fan.SetFanSpeed(0);

                            SetState(room, fan, false,
                                "Air quality and smoke normal");
                        }

                        // Otherwise retain the previous state
                        // because a sensor reading is unavailable.

                        break;
                }
            }
        }

        // Change controller state and record the action.
        private void SetState(
            Room room,
            Controller controller,
            bool turnOn,
            string reason)
        {
            // Prevent duplicate commands during every polling cycle.
            if (controller.IsOn == turnOn)
                return;

            if (turnOn)
                controller.TurnOn();
            else
                controller.TurnOff();

            string action = turnOn ? "TurnOn" : "TurnOff";

            // P31 - Record the automatic command.
            database.LogCommand(
                room.RoomID,
                controller.DeviceID,
                action,
                reason,
                "System",
                "Success");

            // Record the equipment state change.
            database.LogEvent(
                room.RoomID,
                controller.DeviceID,
                "AutomaticResponse",
                $"{controller.DeviceID}: {action}. {reason}",
                "System");
        }
    }
}
