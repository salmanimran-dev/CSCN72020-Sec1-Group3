using HCRMS;
using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;
using Microsoft.Data.Sqlite;

// =====================================
// P17 - Database and dashboard logic tests
// =====================================

// Each test run uses a separate temporary database.

int passed = 0;
int failed = 0;

// Reports whether a test passed or failed.
void Check(string name, bool condition)
{
    if (condition)
    {
        Console.WriteLine($"PASS: {name}");
        passed++;
    }
    else
    {
        Console.WriteLine($"FAIL: {name}");
        failed++;
    }
}

string tempFolder = Path.Combine(Path.GetTempPath(), "hcrms-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempFolder);
string dbPath = Path.Combine(tempFolder, "test.db");

try
{
    // Initialize the database and check that all required tables exist.
    DatabaseManager db = new DatabaseManager(dbPath, busyTimeoutSeconds: 1);
    Check("Database initializes", db.Initialize());

    foreach (string table in new[] { "Rooms", "Devices", "Thresholds", "Readings", "Alarms", "Events", "Commands" })
        Check($"Table {table} exists", Count(dbPath, $"SELECT COUNT(*) FROM sqlite_master WHERE name = '{table}'") == 1);

    // Create the default rooms and sensors.
    List<Room> rooms = RoomFactory.CreateDefaultRooms();
    Check("Three rooms (ICU, NICU, OR)", rooms.Count == 3);
    Check("Each room has seven sensors", rooms.All(r => r.Sensors.Count == 7));

    // Start the monitor and save the initial room and sensor data.
    ScriptedSource source = new ScriptedSource();
    ScadaMonitor monitor = new ScadaMonitor(rooms, source, db);
    List<SensorAlert> raised = new List<SensorAlert>();
    monitor.AlertRaised += (_, alert) => raised.Add(alert);
    monitor.Start();

    Check("Rooms saved", Count(dbPath, "SELECT COUNT(*) FROM Rooms") == 3);
    Check("Devices saved (3 rooms x 7 sensors + 1 alarm + 4 controllers)", Count(dbPath, "SELECT COUNT(*) FROM Devices") == 36);
    Check("Default thresholds saved", Count(dbPath, "SELECT COUNT(*) FROM Thresholds") == 21);
    Check("Start-up event logged", Count(dbPath, "SELECT COUNT(*) FROM Events WHERE EventType = 'SystemStart'") == 1);

    // Test saving events and retrieving them in the correct order.
    bool firstEventSaved = db.LogEvent(
        "ICU-01", "TEMP-01", "EventLogTest",
        "First test event", "System");

    bool secondEventSaved = db.LogEvent(
        null, null, "EventLogTestLatest",
        "Second test event", "System");

    Check("Event log saves new events",
        firstEventSaved && secondEventSaved);

    List<EventRecord> recentEvents = db.GetEvents(2);

    Check("Event log returns newest events first",
        recentEvents.Count == 2 &&
        recentEvents[0].EventType == "EventLogTestLatest" &&
        recentEvents[1].EventType == "EventLogTest");

    Check("Event log supports events without room or device IDs",
        recentEvents.Count == 2 &&
        recentEvents[0].RoomID == null &&
        recentEvents[0].DeviceID == null);

    // Test saving commands, their results and optional room/device IDs.
    bool commandSaved = db.LogCommand(
        "ICU-01", "TEMP-01", "ThresholdChange",
        "Temperature threshold changed to 30",
        "Admin", "Success");

    bool failedCommandSaved = db.LogCommand(
        null, null, "DeviceControl",
        "Device control request failed",
        "Operator", "Failed");

    Check("Command log saves new commands",
        commandSaved && failedCommandSaved);

    List<CommandRecord> recentCommands = db.GetCommands(2);

    Check("Command log returns newest commands first",
        recentCommands.Count == 2 &&
        recentCommands[0].CommandType == "DeviceControl" &&
        recentCommands[1].CommandType == "ThresholdChange");

    Check("Command log stores command results",
        recentCommands.Count == 2 &&
        recentCommands[0].Result == "Failed" &&
        recentCommands[1].Result == "Success");

    Check("Command log supports commands without room or device IDs",
        recentCommands.Count == 2 &&
        recentCommands[0].RoomID == null &&
        recentCommands[0].DeviceID == null);

    Room icu = rooms[0];
    Room nicu = rooms[1];
    Sensor icuTemp = icu.Sensors.First(s => s.DeviceID == "TEMP-01");
    Sensor nicuTemp = nicu.Sensors.First(s => s.DeviceID == "TEMP-01");

    // Test that normal readings are saved without raising alerts.
    source.Enqueue(ScriptedSource.NormalFrame(rooms));
    monitor.Poll();
    Check("Normal reading shows Normal", icuTemp.Status == "Normal" && icuTemp.CurrentValue == 22.0);
    Check("Normal readings raise no alert", monitor.ActiveAlerts.Count == 0 && raised.Count == 0);
    Check("Every reading saved (21 per cycle)", Count(dbPath, "SELECT COUNT(*) FROM Readings") == 21);

    // Test that warning readings raise an alert with the correct details.
    var frame = ScriptedSource.NormalFrame(rooms);
    frame[("ICU-01", "TEMP-01")] = 27.0;
    source.Enqueue(frame);
    monitor.Poll();
    Check("Warning reading shows Warning", icuTemp.Status == "Warning");
    Check("Warning alert raised", raised.Count == 1 && raised[0].Level == "Warning");
    Check("Alert has room, sensor and time",
        raised[0].RoomID == "ICU-01" && raised[0].DeviceID == "TEMP-01" && raised[0].Timestamp != default);

    // Check that a reading in one room does not affect another room.
    Check("NICU temperature unaffected by ICU reading", nicuTemp.Status == "Normal");

    // Test that critical readings raise an alert and activate the room alarm.
    frame = ScriptedSource.NormalFrame(rooms);
    frame[("ICU-01", "TEMP-01")] = 32.0;
    source.Enqueue(frame);
    monitor.Poll();
    Check("Critical reading shows Critical", icuTemp.Status == "Critical");
    Check("Critical alert raised", raised.Count == 2 && raised[1].Level == "Critical");

    Check("ICU alarm sounds for the critical alert", monitor.Alarms.GetAlarmController("ICU-01").IsOn);
    Check("NICU alarm stays silent", !monitor.Alarms.GetAlarmController("NICU-01").IsOn);

    // Check that critical alarms are saved and linked to their alerts.
    List<AlarmRecord> alarms = db.GetAlarms("ICU-01", 100);
    Check("Critical alarm saved in SQLite",
        alarms.Count == 2 && alarms[0].Level == "Critical" && alarms[0].Value == 32.0);
    Check("Alert linked to its alarm row", raised[1].AlarmID == alarms[0].AlarmID);

    // Check that repeated critical readings do not create duplicate alerts.
    source.Enqueue(frame);
    monitor.Poll();
    Check("No duplicate alert while still Critical", raised.Count == 2);

    // Test that missing sensor data changes the sensor status to Failed.
    frame = ScriptedSource.NormalFrame(rooms);
    frame.Remove(("ICU-01", "HUM-01"));
    source.Enqueue(frame);
    monitor.Poll();
    Sensor icuHum = icu.Sensors.First(s => s.DeviceID == "HUM-01");
    Check("Missing reading marks sensor Failed", icuHum.Status == "Failed");
    Check("Failed alert raised", raised.Last().Level == "Failed" && raised.Last().Value == null);
    Check("Failed reading saved without a value",
        Count(dbPath, "SELECT COUNT(*) FROM Readings WHERE DeviceID = 'HUM-01' AND Status = 'Failed' AND Value IS NULL") == 1);

    // P19: the trend graph reads one sensor's saved readings, oldest first
    List<ReadingRecord> icuTempTrend = db.GetReadings("ICU-01", "TEMP-01", DateTime.Now.AddMinutes(-5));
    Check("Trend returns every reading for one sensor", icuTempTrend.Count == 5);
    Check("Trend readings are oldest first",
        icuTempTrend.First().Value == 22.0 && icuTempTrend.Zip(icuTempTrend.Skip(1)).All(pair => pair.First.Timestamp <= pair.Second.Timestamp));
    Check("Trend includes the critical reading", icuTempTrend.Any(r => r.Value == 32.0 && r.Status == "Critical"));
    Check("Trend keeps the failed reading as a gap",
        db.GetReadings("ICU-01", "HUM-01", DateTime.Now.AddMinutes(-5)).Last() is { Value: null, Status: "Failed" });
    Check("Trend only returns readings in the time range",
        db.GetReadings("ICU-01", "TEMP-01", DateTime.Now.AddMinutes(1)).Count == 0);

    // Test acknowledging an active alarm and saving the acknowledgement.
    SensorAlert criticalAlert = raised[1];
    int activeBefore = monitor.ActiveAlerts.Count;
    monitor.Acknowledge(criticalAlert);
    Check("Acknowledged alert leaves the active list", monitor.ActiveAlerts.Count == activeBefore - 1);
    Check("Alarm stops once the critical alert is acknowledged", !monitor.Alarms.GetAlarmController("ICU-01").IsOn);
    Check("Alarm on and off are logged",
        Count(dbPath, "SELECT COUNT(*) FROM Events WHERE EventType IN ('AlarmOn', 'AlarmOff') AND RoomID = 'ICU-01'") == 2);
    AlarmRecord ackRow = db.GetAlarms("ICU-01", 100).First(a => a.AlarmID == criticalAlert.AlarmID);
    Check("Acknowledgement saved with its time", ackRow.Acknowledged && ackRow.AcknowledgedAt != null);
    Check("Acknowledgement event logged",
        Count(dbPath, "SELECT COUNT(*) FROM Events WHERE EventType = 'AlarmAcknowledged'") == 1);

    Check("Active alarm acknowledgement saved in Command Log",
        db.GetCommands(20).Any(c =>
            c.CommandType == "AlarmAcknowledgement" &&
            c.RoomID == "ICU-01" &&
            c.Result == "Success"));

    // Test alarm history filtering and acknowledgement of an active history record.
    Check("Alarm history filtered by room", db.GetAlarms("NICU-01", 100).Count == 0);

    SensorAlert warningAlert = raised[0];
    AlarmRecord warningRow = db.GetAlarms("ICU-01", 100).First(a => a.AlarmID == warningAlert.AlarmID);
    int activeBeforeHistory = monitor.ActiveAlerts.Count;
    monitor.Acknowledge(warningRow);
    Check("History acknowledge also clears the active alert", monitor.ActiveAlerts.Count == activeBeforeHistory - 1);
    Check("History acknowledge is saved",
        db.GetAlarms("ICU-01", 100).First(a => a.AlarmID == warningAlert.AlarmID).Acknowledged);

    // Test acknowledging an older alarm that is no longer active.
    long? oldAlarmId = db.LogAlarm(DateTime.Now.AddDays(-1), "OR-01", "SMOKE-01", 30.0, "Critical");
    monitor.Acknowledge(db.GetAlarms("OR-01", 100).First(a => a.AlarmID == oldAlarmId));
    Check("Alarm from an earlier run can be acknowledged",
        db.GetAlarms("OR-01", 100).First(a => a.AlarmID == oldAlarmId).Acknowledged);
    Check("History alarm acknowledgement saved in Command Log",
        db.GetCommands(20).Any(c =>
            c.CommandType == "AlarmAcknowledgement" &&
            c.RoomID == "OR-01" &&
            c.Description.Contains("Alarm History") &&
            c.Result == "Success"));

    // Test threshold validation, updates and saving limits between restarts.
    Sensor icuSmoke = icu.Sensors.First(s => s.DeviceID == "SMOKE-01");
    Check("Warning limit above critical is rejected", ScadaMonitor.ValidateThreshold(icuSmoke, 30, 20) != null);
    Check("Limit outside the sensor's range is rejected", ScadaMonitor.ValidateThreshold(icuTemp, 25, 80) != null);
    Check("Valid limits are accepted", ScadaMonitor.ValidateThreshold(icuSmoke, 8, 20) == null);
    monitor.SetThreshold(icu, icuSmoke, 8, 20);
    Check("New limits apply straight away", icuSmoke.WarningLimit == 8 && icuSmoke.CriticalLimit == 20);
    Check("Threshold change is saved in Command Log",
        db.GetCommands(10).Any(c =>
            c.CommandType == "ThresholdChange" &&
            c.RoomID == "ICU-01" &&
            c.DeviceID == "SMOKE-01" &&
            c.Result == "Success"));

    // Restart the monitor to check that saved thresholds are loaded again.
    List<Room> restarted = RoomFactory.CreateDefaultRooms();
    new ScadaMonitor(restarted, new ScriptedSource(), db).Start();
    Sensor restartedSmoke = restarted[0].Sensors.First(s => s.DeviceID == "SMOKE-01");
    Check("Saved limits are loaded on the next start", restartedSmoke.WarningLimit == 8 && restartedSmoke.CriticalLimit == 20);
    Check("Other rooms keep their own limits",
        restarted[1].Sensors.First(s => s.DeviceID == "SMOKE-01").WarningLimit == 10);

    // Test that pending writes are saved after a temporary database lock.
    long eventsBefore = Count(dbPath, "SELECT COUNT(*) FROM Events");
    using (SqliteConnection locker = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        locker.Open();
        using SqliteCommand begin = locker.CreateCommand();
        begin.CommandText = "BEGIN EXCLUSIVE;";
        begin.ExecuteNonQuery();

        bool saved = db.LogEvent("ICU-01", null, "Test", "Written while the database was locked.", "System");
        Check("Write while locked is kept, not lost", !saved && db.PendingWriteCount == 1);
        Check("Locked database reported", db.LastError != null);

        using SqliteCommand rollback = locker.CreateCommand();
        rollback.CommandText = "ROLLBACK;";
        rollback.ExecuteNonQuery();
    }
    Check("Kept record saved once the database is back",
        db.FlushPending() && db.PendingWriteCount == 0 && Count(dbPath, "SELECT COUNT(*) FROM Events") == eventsBefore + 1);

    // Test CSV loading, invalid data handling and reading order.
    string csvFolder = Path.Combine(tempFolder, "SimulatedData");
    Directory.CreateDirectory(csvFolder);
    File.WriteAllLines(Path.Combine(csvFolder, "icu.csv"), new[]
    {
        "timestamp,roomId,sensorId,value",
        "2026-11-20 08:00:00,ICU-01,TEMP-01,22.5",
        "2026-11-20 08:00:00,icu-01,hum-01,45",
        "2026-11-20 08:00:02,ICU-01,TEMP-01,31.0",
        "2026-11-20 08:00:02,ICU-01,HUM-01,abc",
        "not-a-date,ICU-01,TEMP-01,20"
    });

    CsvReadingSource? csv = CsvReadingSource.FromFolder(csvFolder);
    Check("CSV file loads (bad line skipped)", csv != null && csv.FrameCount == 2);
    if (csv != null)
    {
        var first = csv.NextReadings();
        Check("CSV first time step read", first[("ICU-01", "TEMP-01")] == 22.5 && first[("ICU-01", "HUM-01")] == 45);
        var second = csv.NextReadings();
        Check("CSV invalid value becomes no data", second[("ICU-01", "TEMP-01")] == 31.0 && second[("ICU-01", "HUM-01")] == null);
        Check("CSV loops back to the start", csv.NextReadings()[("ICU-01", "TEMP-01")] == 22.5);
    }

    // Check that the simulator is used when no CSV data is available.
    Check("No CSV files uses the simulator",
        ReadingSources.Create(Path.Combine(tempFolder, "missing"), rooms) is SimulatedReadingSource);
    Check("Simulator gives a reading for all 21 sensors",
        new SimulatedReadingSource(rooms, seed: 1).NextReadings().Count == 21);

    // Stop the monitor and check that the shutdown event is saved.
    monitor.Stop();
    Check("Stop event logged", Count(dbPath, "SELECT COUNT(*) FROM Events WHERE EventType = 'SystemStop'") == 1);
}
catch (Exception ex)
{
    Console.WriteLine($"FAIL: Unexpected exception: {ex}");
    failed++;
}
finally
{
    // Remove the temporary database and test folder.
    try { Directory.Delete(tempFolder, recursive: true); } catch { }
}

// Display the final test results.
Console.WriteLine($"\nTests passed: {passed}");
Console.WriteLine($"Tests failed: {failed}");

// Return a failure code if any test failed.
if (failed > 0)
{
    Environment.ExitCode = 1;
}

// Counts matching records in the test database.
static long Count(string path, string sql)
{
    using SqliteConnection connection = new SqliteConnection($"Data Source={path};Pooling=False");
    connection.Open();
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt64(command.ExecuteScalar());
}

// Provides controlled sensor readings for each test.
class ScriptedSource : IReadingSource
{
    private readonly Queue<Dictionary<(string RoomID, string DeviceID), double?>> frames =
        new Queue<Dictionary<(string RoomID, string DeviceID), double?>>();

    public string Description => "Scripted test data";

    public void Enqueue(Dictionary<(string RoomID, string DeviceID), double?> frame)
    {
        frames.Enqueue(frame);
    }

    public Dictionary<(string RoomID, string DeviceID), double?> NextReadings()
    {
        return frames.Count > 0 ? frames.Dequeue() : new Dictionary<(string RoomID, string DeviceID), double?>();
    }

    // Creates normal readings for all sensors in all rooms.
    public static Dictionary<(string RoomID, string DeviceID), double?> NormalFrame(IEnumerable<Room> rooms)
    {
        Dictionary<string, double> normal = new Dictionary<string, double>
        {
            ["TEMP-01"] = 22.0,
            ["HUM-01"] = 45.0,
            ["OXY-01"] = 20.9,
            ["AQI-01"] = 40.0,
            ["PRESS-01"] = 5.0,
            ["SMOKE-01"] = 1.0,
            ["PWR-01"] = 220.0
        };

        Dictionary<(string RoomID, string DeviceID), double?> frame = new Dictionary<(string RoomID, string DeviceID), double?>();
        foreach (Room room in rooms)
        {
            foreach (Sensor sensor in room.Sensors)
                frame[(room.RoomID, sensor.DeviceID)] = normal[sensor.DeviceID];
        }
        return frame;
    }
}
