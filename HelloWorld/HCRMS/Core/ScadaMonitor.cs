
using HCRMS;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS.Core
{
    public class ScadaMonitor
    {
        private readonly IReadingSource source;
        private readonly DatabaseManager database;

        public IReadOnlyList<Room> Rooms { get; }

        // P13 - Threshold and device management.
        public ThresholdManager Thresholds { get; }
        public DeviceManager Devices { get; }

        // P15 - Existing alarm management.
        public AlarmManager Alarms { get; }

        // P18 - Manual equipment controls.
        public ControllerManager Controllers { get; }

        // P20 - Automatic equipment responses.
        public AutomaticResponseManager Responses { get; }

        // Figma redesign - signed-in staff member.
        private UserSession? session;

        public UserSession? Session
        {
            get { return session; }
            set
            {
                session = value;
                Controllers.Session = value;
                Alarms.Session = value;
                Thresholds.Session = value;
            }
        }

        public IReadOnlyList<SensorAlert> ActiveAlerts
            => Alarms.ActiveAlerts;

        // Pass alarm events to the dashboard.
        public event EventHandler<SensorAlert>? AlertRaised
        {
            add { Alarms.AlertRaised += value; }
            remove { Alarms.AlertRaised -= value; }
        }

        public ScadaMonitor(
            IEnumerable<Room> rooms,
            IReadingSource source,
            DatabaseManager database)
        {
            this.source = source;
            this.database = database;

            // Initialize the P13 managers.
            Devices = new DeviceManager(rooms);
            Thresholds = new ThresholdManager(database);

            Rooms = Devices.Rooms;

            // Initialize the existing alarm manager.
            Alarms = new AlarmManager(database);

            // Initialize the P18 controller manager.
            Controllers = new ControllerManager(database);

            // P20 - Initialize automatic responses.
            Responses = new AutomaticResponseManager(database);
        }

        // Initializes monitoring and loads saved thresholds.
        public void Start()
        {
            database.Initialize();

            foreach (Room room in Rooms)
            {
                database.SaveRoom(room);
                Alarms.AddRoom(room);

                database.SaveDevice(room.RoomID, room.HVAC.DeviceID, "HVAC", null);
                database.SaveDevice(room.RoomID, room.Ventilation.DeviceID, "Ventilation", null);
                database.SaveDevice(room.RoomID, room.Humidifier.DeviceID, "Humidifier", null);
                database.SaveDevice(room.RoomID, room.Dehumidifier.DeviceID, "Dehumidifier", null);

                // P20 - Reuse the existing room controllers.
                Responses.AddRoom(room);

                foreach (Sensor sensor in room.Sensors)
                {
                    database.SaveDevice(
                        room.RoomID,
                        sensor,
                        SensorNames.For(sensor));

                    // P13 - Load thresholds through ThresholdManager.
                    Thresholds.LoadThreshold(room, sensor);
                }
            }

            database.LogEvent(
                null,
                null,
                "SystemStart",
                $"Monitoring started using {source.Description}.",
                "System");
        }

        // Reads sensors, updates their status and checks alarms.
        public void Poll()
        {
            DateTime now = DateTime.Now;
            var readings = source.NextReadings();

            foreach (Room room in Rooms)
            {
                foreach (Sensor sensor in room.Sensors)
                {
                    readings.TryGetValue(
                        (room.RoomID, sensor.DeviceID),
                        out double? value);

                    // P13 - Process readings through DeviceManager.
                    Devices.UpdateSensor(
                        room.RoomID,
                        sensor.DeviceID,
                        value);

                    // P15 - Check whether an alarm is required.
                    Alarms.CheckSensor(room, sensor, now);
                }

                // P20 - Evaluate automatic responses after
                // all sensors in the room have been updated.
                Responses.EvaluateRoom(room);

                // Save all sensor readings to SQLite.
                database.LogReadings(
                    room.RoomID, room.Sensors, now);
            }

            // Update the alarm controllers.
            Alarms.UpdateAlarmControllers();
        }

        // Maintains compatibility with existing tests.
        public static void ApplyReading(
            Sensor sensor, double? value)
        {
            DeviceManager.ApplyReading(sensor, value);
        }

        // Acknowledges an active alert.
        public void Acknowledge(SensorAlert alert)
        {
            Alarms.Acknowledge(alert);
        }

        // Acknowledges an alarm from the history page.
        public void Acknowledge(AlarmRecord alarm)
        {
            Alarms.Acknowledge(alarm);
        }

        // Maintains compatibility with the existing settings page.
        public static (double Min, double Max) PhysicalRange(
            Sensor sensor)
        {
            return ThresholdManager.PhysicalRange(sensor);
        }

        // Delegates threshold validation to ThresholdManager.
        public static string? ValidateThreshold(
            Sensor sensor,
            double warningLimit,
            double criticalLimit)
        {
            return ThresholdManager.ValidateThreshold(
                sensor, warningLimit, criticalLimit);
        }

        // Delegates threshold updates to ThresholdManager.
        public void SetThreshold(
            Room room,
            Sensor sensor,
            double warningLimit,
            double criticalLimit)
        {
            string details = $"Warning: {warningLimit:0.##}, Critical: {criticalLimit:0.##} {sensor.Unit}";
            string actor = session?.RoleName ?? "HMI user";

            try
            {
                Thresholds.SetThreshold(
                    room, sensor, warningLimit, criticalLimit);
            }
            catch (Exception ex) when (ex is ArgumentException or PermissionDeniedException)
            {
                // Rejected changes are logged too,
                // and the old limits stay in use.
                database.LogCommand(
                    room.RoomID,
                    sensor.DeviceID,
                    "ThresholdChange",
                    $"{details} Rejected: {ex.Message}",
                    actor,
                    "Failed");

                throw;
            }

            database.LogCommand(
                room.RoomID,
                sensor.DeviceID,
                "ThresholdChange",
                details,
                actor,
                "Success");
        }

        // Logs shutdown and saves pending database operations.
        public void Stop()
        {
            database.LogEvent(
                null,
                null,
                "SystemStop",
                "Monitoring stopped.",
                "System");

            database.FlushPending();
        }
    }
}
