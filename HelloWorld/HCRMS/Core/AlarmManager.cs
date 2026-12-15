using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS.Core
{
    // P15 - Checks every reading for a change of level and raises alerts (FR-05, FR-06, IR-06),
    // saves each alarm to SQLite, handles acknowledgements (FR-07) and drives each room's alarm
    public class AlarmManager
    {
        private readonly DatabaseManager database;

        // Last status of each sensor, so alerts are only raised on a change
        private readonly Dictionary<(string RoomID, string DeviceID), string> lastStatus =
            new Dictionary<(string RoomID, string DeviceID), string>();

        private readonly List<SensorAlert> activeAlerts = new List<SensorAlert>();

        // One alarm (sounder and light) per room, by RoomID
        private readonly Dictionary<string, AlarmController> alarmControllers = new Dictionary<string, AlarmController>();

        // Alerts that have not been acknowledged yet
        public IReadOnlyList<SensorAlert> ActiveAlerts => activeAlerts;

        // Raised once for each new alert
        public event EventHandler<SensorAlert>? AlertRaised;

        public AlarmManager(DatabaseManager database)
        {
            this.database = database;
        }

        // Gives the room its alarm and saves it as a device
        public void AddRoom(Room room)
        {
            AlarmController alarm = new AlarmController("ALARM-01");
            alarmControllers[room.RoomID] = alarm;
            database.SaveDevice(room.RoomID, alarm.DeviceID, "Alarm", null);
        }

        public AlarmController GetAlarmController(string roomId)
        {
            return alarmControllers[roomId];
        }

        // Raises an alert and saves an alarm when a sensor moves to Warning, Critical or Failed
        public void CheckSensor(Room room, Sensor sensor, DateTime now)
        {
            var key = (room.RoomID, sensor.DeviceID);
            string previous = lastStatus.TryGetValue(key, out string? status) ? status : "Normal";
            lastStatus[key] = sensor.Status;

            if (sensor.Status == previous || sensor.Status == "Normal")
                return;

            double? value = null;
            if (double.IsFinite(sensor.CurrentValue))
                value = sensor.CurrentValue;

            long? alarmId = database.LogAlarm(now, room.RoomID, sensor.DeviceID, value, sensor.Status);

            SensorAlert alert = new SensorAlert
            {
                AlarmID = alarmId,
                Timestamp = now,
                RoomID = room.RoomID,
                DeviceID = sensor.DeviceID,
                SensorName = SensorNames.For(sensor),
                Value = value,
                Unit = sensor.Unit,
                Level = sensor.Status
            };

            activeAlerts.Add(alert);
            AlertRaised?.Invoke(this, alert);
        }

        // True while the room has a critical alert nobody has acknowledged
        public bool HasUnacknowledgedCritical(string roomId)
        {
            return activeAlerts.Any(a => a.RoomID == roomId && a.Level == "Critical");
        }

        // Turns each room's alarm on while it has an unacknowledged critical alert, and off after
        public void UpdateAlarmControllers()
        {
            foreach (var (roomId, alarm) in alarmControllers)
            {
                bool critical = HasUnacknowledgedCritical(roomId);
                if (critical && !alarm.IsOn)
                {
                    alarm.TurnOn();
                    database.LogEvent(roomId, alarm.DeviceID, "AlarmOn", "Alarm sounding for a critical alert.", "System");
                }
                else if (!critical && alarm.IsOn)
                {
                    alarm.TurnOff();
                    database.LogEvent(roomId, alarm.DeviceID, "AlarmOff", "Alarm stopped: critical alerts acknowledged.", "System");
                }
            }
        }

        // Figma redesign - the signed-in staff member (null when no sign-in is in use)
        public UserSession? Session { get; set; }

        private string Actor => Session?.RoleName ?? "HMI user";

        // Only nurses and administrators may acknowledge; a rejected attempt is logged
        private void RequireAcknowledge(string roomId, string deviceId, string what)
        {
            if (Session == null || Session.Can(Permission.AcknowledgeAlarms))
                return;

            string message = $"{Session.RoleName} is not allowed to acknowledge alarms.";
            database.LogCommand(roomId, deviceId, "AlarmAcknowledgement",
                $"{what} Rejected: {message}", Actor, "Failed");
            throw new PermissionDeniedException(message);
        }

        // Saves the acknowledgement and its time (FR-07)
        public void Acknowledge(SensorAlert alert)
        {
            if (!activeAlerts.Contains(alert))
                return;

            RequireAcknowledge(alert.RoomID, alert.DeviceID, $"{alert.Level} alert on {alert.SensorName}.");

            if (alert.AlarmID != null)
                database.AcknowledgeAlarm(alert.AlarmID.Value, DateTime.Now);

            database.LogEvent(alert.RoomID, alert.DeviceID, "AlarmAcknowledged",
                              $"{alert.Level} alert on {alert.SensorName} ({alert.ValueText}) acknowledged.",
                              Actor);
            database.LogCommand(
                alert.RoomID,
                alert.DeviceID,
                "AlarmAcknowledgement",
                $"{alert.Level} alert on {alert.SensorName} acknowledged.",
                Actor,
                "Success");

            activeAlerts.Remove(alert);
            UpdateAlarmControllers();
        }

        // Acknowledges a saved alarm from the Alarm History page, including alarms from earlier runs
        public void Acknowledge(AlarmRecord alarm)
        {
            if (alarm.Acknowledged)
                return;

            RequireAcknowledge(alarm.RoomID, alarm.DeviceID, $"{alarm.Level} alarm #{alarm.AlarmID}.");

            // If the alarm is still in the active list, acknowledge it there too
            SensorAlert? active = activeAlerts.Find(a => a.AlarmID == alarm.AlarmID);
            if (active != null)
            {
                Acknowledge(active);
                return;
            }

            database.AcknowledgeAlarm(alarm.AlarmID, DateTime.Now);
            database.LogEvent(alarm.RoomID, alarm.DeviceID, "AlarmAcknowledged",
                              $"{alarm.Level} alarm #{alarm.AlarmID} acknowledged from Alarm History.",
                              Actor);
            database.LogCommand(
                alarm.RoomID,
                alarm.DeviceID,
                "AlarmAcknowledgement",
                $"{alarm.Level} alarm #{alarm.AlarmID} acknowledged from Alarm History.",
                Actor,
                "Success");
        }
    }
}
