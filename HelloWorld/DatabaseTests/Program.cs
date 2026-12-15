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

    // Figma redesign: role permissions are enforced when commands run, and every attempt is logged
    monitor.Session = new UserSession(StaffRole.HealthcareAssistant);
    bool assistantBlocked = false;
    try { monitor.Controllers.SetHVAC(icu, true); }
    catch (PermissionDeniedException) { assistantBlocked = true; }
    Check("Healthcare assistant cannot control equipment", assistantBlocked && !icu.HVAC.IsOn);
    Check("Rejected command is logged as Failed with the role",
        db.GetCommands(5).Any(c => c.CommandType == "HVACOn" && c.Result == "Failed" && c.UserRole == "Healthcare Assistant"));

    bool thresholdBlocked = false;
    try { monitor.SetThreshold(icu, icuSmoke, 9, 21); }
    catch (PermissionDeniedException) { thresholdBlocked = true; }
    Check("Only administrators can change thresholds", thresholdBlocked && icuSmoke.WarningLimit == 8);

    monitor.Session = new UserSession(StaffRole.Nurse);
    monitor.Controllers.SetHVAC(icu, true);
    Check("Nurse can control equipment and is named in the log",
        icu.HVAC.IsOn && db.GetCommands(5).Any(c => c.CommandType == "HVACOn" && c.Result == "Success" && c.UserRole == "Nurse"));

    bool outOfRange = false;
    try { monitor.Controllers.SetTemperature(icu, 35); }
    catch (ArgumentOutOfRangeException) { outOfRange = true; }
    Check("Setpoint outside 16-30 °C is rejected and logged as Failed",
        outOfRange && icu.HVAC.TemperatureSetpoint == 22.0 &&
        db.GetCommands(5).Any(c => c.CommandType == "TemperatureSetpoint" && c.Result == "Failed"));
    monitor.Controllers.SetHVAC(icu, false);
    monitor.Session = null;

    // Demo access codes: six digits, checked against the stored hash
    string codesPath = Path.Combine(tempFolder, "codes.json");
    File.WriteAllText(codesPath, $"{{\"Nurse\": \"{AccessCodes.Hash("246810")}\"}}");
    AccessCodes? codes = AccessCodes.Load(codesPath);
    Check("Correct access code is accepted", codes != null && codes.Verify(StaffRole.Nurse, "246810"));
    Check("Wrong or short access codes are refused",
        codes != null && !codes.Verify(StaffRole.Nurse, "246811") && !codes.Verify(StaffRole.Nurse, "2468") &&
        !codes.Verify(StaffRole.Administrator, "246810"));
    Check("Missing access code file is reported", AccessCodes.Load(Path.Combine(tempFolder, "none.json")) == null);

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

    {
// P20 - Automatic device response tests
// =====================================

// Retrieve the controllers for the ICU.
var icuControllers = monitor.Responses.GetControllers("ICU-01");

var hvac = icuControllers.OfType<HVACController>().Single();
var humidifier = icuControllers.OfType<HumidifierController>().Single();
var dehumidifier = icuControllers.OfType<DehumidifierController>().Single();
var fan = icuControllers.OfType<VentilationFanController>().Single();

var nicuHvac = monitor.Responses.GetControllers("NICU-01")
    .OfType<HVACController>().Single();

// Test 1: Each room has four automatic controllers.
Check("P20 - Four controllers per room",
    rooms.All(r => monitor.Responses.GetControllers(r.RoomID).Count == 4));

// Test 2: Normal readings keep controllers off.
frame = ScriptedSource.NormalFrame(rooms);
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Normal readings keep controllers off",
    icuControllers.All(c => !c.IsOn));

// Test 3: High temperature activates HVAC.
frame = ScriptedSource.NormalFrame(rooms);
frame[("ICU-01", "TEMP-01")] = 32.0;
source.Enqueue(frame);
monitor.Poll();

Check("P20 - High temperature activates HVAC", hvac.IsOn);

// Test 4: Controllers operate independently in each room.
Check("P20 - NICU HVAC remains off", !nicuHvac.IsOn);

// Test 5: Automatic command is saved.
Check("P20 - HVAC activation logged",
    db.GetCommands(100).Any(c =>
        c.RoomID == "ICU-01" &&
        c.DeviceID == "HVAC-01" &&
        c.CommandType == "TurnOn" &&
        c.Result == "Success"));

// Test 6: Automatic event is saved.
Check("P20 - Automatic response event logged",
    Count(dbPath,
        "SELECT COUNT(*) FROM Events " +
        "WHERE EventType = 'AutomaticResponse' " +
        "AND DeviceID = 'HVAC-01'") > 0);

// Test 7: Repeated readings do not duplicate commands.
long commandsBefore = Count(dbPath,
    "SELECT COUNT(*) FROM Commands");

source.Enqueue(frame);
monitor.Poll();

Check("P20 - No duplicate automatic commands",
    Count(dbPath, "SELECT COUNT(*) FROM Commands") == commandsBefore);

// Test 8: Missing temperature reading marks sensor Failed.
frame = ScriptedSource.NormalFrame(rooms);
frame.Remove(("ICU-01", "TEMP-01"));
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Missing temperature reading detected",
    icuTemp.Status == "Failed");

// Test 9: HVAC retains its state during sensor failure.
Check("P20 - HVAC remains on during sensor failure",
    hvac.IsOn);

// Test 10: Repeated failure does not duplicate alerts.
int alertsBeforeFailure = raised.Count;

source.Enqueue(frame);
monitor.Poll();

Check("P20 - No duplicate failure alerts",
    raised.Count == alertsBeforeFailure);

// Test 11: Sensor recovers and HVAC turns off.
frame = ScriptedSource.NormalFrame(rooms);
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Temperature sensor recovers",
    icuTemp.Status == "Normal");

Check("P20 - HVAC turns off after recovery",
    !hvac.IsOn);

// Test 13: Low humidity activates humidifier.
frame = ScriptedSource.NormalFrame(rooms);
frame[("ICU-01", "HUM-01")] = 30.0;
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Low humidity activates humidifier",
    humidifier.IsOn && !dehumidifier.IsOn);

// Test 14: High humidity activates dehumidifier.
frame = ScriptedSource.NormalFrame(rooms);
frame[("ICU-01", "HUM-01")] = 75.0;
source.Enqueue(frame);
monitor.Poll();

Check("P20 - High humidity activates dehumidifier",
    dehumidifier.IsOn && !humidifier.IsOn);

// Test 15: Failed humidity sensor retains controller state.
frame.Remove(("ICU-01", "HUM-01"));
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Humidity failure retains controller state",
    dehumidifier.IsOn && !humidifier.IsOn);

// Test 16: Normal humidity turns both controllers off.
frame = ScriptedSource.NormalFrame(rooms);
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Normal humidity disables both controllers",
    !humidifier.IsOn && !dehumidifier.IsOn);

// Test 17: Poor air quality activates ventilation.
frame = ScriptedSource.NormalFrame(rooms);
frame[("ICU-01", "AQI-01")] = 160.0;
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Poor air quality activates ventilation",
    fan.IsOn && fan.FanSpeed == 100);

// Test 18: Smoke keeps ventilation active.
frame = ScriptedSource.NormalFrame(rooms);
frame[("ICU-01", "SMOKE-01")] = 30.0;
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Smoke activates ventilation",
    fan.IsOn && fan.FanSpeed == 100);

// Test 19: Failed air quality sensor retains fan state.
frame = ScriptedSource.NormalFrame(rooms);
frame.Remove(("ICU-01", "AQI-01"));
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Ventilation remains on during sensor failure",
    fan.IsOn && fan.FanSpeed == 100);

// Test 20: Both sensors recover and ventilation stops.
frame = ScriptedSource.NormalFrame(rooms);
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Normal air quality and smoke stop ventilation",
    !fan.IsOn && fan.FanSpeed == 0);

// Test 21: Invalid numeric readings are detected.
frame = ScriptedSource.NormalFrame(rooms);
frame[("ICU-01", "TEMP-01")] = double.NaN;
source.Enqueue(frame);
monitor.Poll();

Check("P20 - Invalid numeric reading marks sensor Failed",
    icuTemp.Status == "Failed");

// Test 22: Invalid readings do not activate equipment.
Check("P20 - Invalid reading does not activate HVAC",
    !hvac.IsOn);

    // Verify P18 and P20 share the same controller.
    Check("P20 - Shared HVAC controller",
        ReferenceEquals(hvac, icu.HVAC));

    // Verify normal readings preserve manual activation.
    monitor.Controllers.SetHVAC(icu, true);
    source.Enqueue(ScriptedSource.NormalFrame(rooms));
    monitor.Poll();

    Check("P20 - Manual HVAC remains on during normal readings",
        icu.HVAC.IsOn);

    // Reset equipment before remaining tests.
    monitor.Controllers.SetHVAC(icu, false);

}

    // Trend graph data (FR-06): cleaning, gap bridging and estimated values
    {
        DateTime t0 = new DateTime(2026, 12, 14, 10, 0, 0);
        List<ReadingRecord> series = new List<ReadingRecord>
        {
            new ReadingRecord(t0.AddSeconds(4), 22.4, "Normal"),          // out of order
            new ReadingRecord(t0, 22.0, "Normal"),
            new ReadingRecord(t0.AddSeconds(2), 22.1, "Normal"),
            new ReadingRecord(t0.AddSeconds(2), 22.2, "Normal"),          // duplicate time, later value wins
            new ReadingRecord(t0.AddSeconds(6), null, "Failed"),          // missing reading
            new ReadingRecord(t0.AddSeconds(8), double.NaN, "Normal"),    // invalid value
            new ReadingRecord(t0.AddSeconds(10), 9999, "Normal"),         // impossible temperature
            new ReadingRecord(t0.AddSeconds(12), 22.6, "Normal"),
            new ReadingRecord(t0.AddSeconds(14), 31.5, "Critical"),       // genuine critical spike
            new ReadingRecord(t0.AddMinutes(30), 21.0, "Normal"),         // app was closed for 30 minutes
            new ReadingRecord(t0.AddMinutes(30).AddSeconds(2), 21.1, "Normal")
        };
        (double lo, double hi) = TrendSeries.PlausibleRange("C");
        List<TrendPoint> clean = TrendSeries.Clean(series, lo, hi);
        Check("Trend data sorted by time", clean.Zip(clean.Skip(1)).All(p => p.First.Time < p.Second.Time));
        Check("Trend duplicate timestamp keeps the last value", clean.Count(p => p.Time == t0.AddSeconds(2)) == 1 &&
              clean.First(p => p.Time == t0.AddSeconds(2)).Value == 22.2);
        Check("Trend skips missing, NaN and impossible values", clean.Count == 7 && clean.All(p => double.IsFinite(p.Value) && p.Value < 100));
        Check("Trend keeps the critical spike", clean.Any(p => p.Value == 31.5));

        List<TrendRun> trendRuns = TrendSeries.Build(series, lo, hi);
        List<TrendRun> bridges = trendRuns.Where(r => r.Estimated).ToList();
        Check("Trend bridges the missing readings and the restart", bridges.Count == 2);
        Check("Restart bridge joins the last reading to the first new one",
              bridges[^1].Points[0].Value == 31.5 && bridges[^1].Points[^1].Value == 21.0 &&
              bridges[^1].Points.All(p => p.Estimated));
        Check("Real trend runs contain no estimated points",
              trendRuns.Where(r => !r.Estimated).SelectMany(r => r.Points).All(p => !p.Estimated));
        Check("Readings 2 s apart are one continuous line",
              TrendSeries.Build(series.Take(4), lo, hi).Count == 1);
        Check("Interpolation is time-based",
              Math.Abs(TrendSeries.Interpolate(new TrendPoint(t0, 20, true), new TrendPoint(t0.AddSeconds(10), 30, true), t0.AddSeconds(4)) - 24) < 1e-9);
        Check("Negative room pressure is a valid reading",
              TrendSeries.IsValid(new ReadingRecord(t0, -12.5, "Normal"), TrendSeries.PlausibleRange("Pa").Min, TrendSeries.PlausibleRange("Pa").Max));

        long savedBefore = Count(dbPath, "SELECT COUNT(*) FROM Readings");
        TrendSeries.Build(db.GetReadings("ICU-01", "TEMP-01", DateTime.MinValue));
        Check("Building the graph saves nothing to the database", Count(dbPath, "SELECT COUNT(*) FROM Readings") == savedBefore);
    }

    // Equipment commands with response times (Controls page)
    {
        EquipmentCommands commands = new EquipmentCommands(monitor.Controllers, EquipmentTiming.Instant);
        List<EquipmentCommandEventArgs> steps = new List<EquipmentCommandEventArgs>();
        commands.Changed += (_, e) => { lock (steps) steps.Add(e); };
        int Logged(string type, string result) => db.GetCommands(500).Count(c => c.RoomID == nicu.RoomID && c.CommandType == type && c.Result == result);

        bool switched = commands.SwitchAsync(nicu, nicu.HVAC.DeviceID, "HVAC", true, "HVACOn", c => c.SetHVAC(nicu, true)).GetAwaiter().GetResult();
        Check("Equipment goes Pending, Starting, then Running",
              switched && nicu.HVAC.IsOn &&
              steps.Select(e => e.State).SequenceEqual(new[] { EquipmentState.Pending, EquipmentState.Starting, EquipmentState.Running }) &&
              commands.StateOf(nicu.RoomID, nicu.HVAC.DeviceID, nicu.HVAC.IsOn) == EquipmentState.Running);
        Check("Confirmed command logged once as Success", Logged("HVACOn", "Success") == 1);

        // Realistic timing: nothing changes or is logged until the unit confirms
        commands.Timing = new EquipmentTiming(TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(250));
        Task<bool> fan = commands.SwitchAsync(nicu, nicu.Ventilation.DeviceID, "Ventilation", true, "VentilationOn", c => c.SetVentilation(nicu, true));
        Check("Command is pending and not yet applied or logged",
              !fan.IsCompleted && commands.IsBusy(nicu.RoomID, nicu.Ventilation.DeviceID) && !nicu.Ventilation.IsOn &&
              commands.StateOf(nicu.RoomID, nicu.Ventilation.DeviceID, false) == EquipmentState.Pending &&
              commands.TargetOf(nicu.RoomID, nicu.Ventilation.DeviceID) == true && Logged("VentilationOn", "Success") == 0);
        bool duplicate = commands.SwitchAsync(nicu, nicu.Ventilation.DeviceID, "Ventilation", true, "VentilationOn", c => c.SetVentilation(nicu, true)).GetAwaiter().GetResult();
        Check("Second command for the same unit is refused while it responds",
              !duplicate && steps.Any(e => e.Step == EquipmentCommandStep.Busy));
        Check("Other rooms are not blocked", !commands.IsBusy(rooms[0].RoomID, rooms[0].Ventilation.DeviceID));
        Check("Command completes after the response time",
              fan.GetAwaiter().GetResult() && nicu.Ventilation.IsOn && Logged("VentilationOn", "Success") == 1 &&
              !commands.IsBusy(nicu.RoomID, nicu.Ventilation.DeviceID));

        // Cancelled at sign-out: logged as Failed, the unit keeps its last state
        Task<bool> humid = commands.SwitchAsync(nicu, nicu.Humidifier.DeviceID, "Humidifier", true, "HumidifierOn", c => c.SetHumidifier(nicu, true));
        commands.CancelAll("signed out");
        Check("Cancelled command does not change the equipment",
              !humid.GetAwaiter().GetResult() && !nicu.Humidifier.IsOn && Logged("HumidifierOn", "Success") == 0);
        Check("Cancelled command logged once as Failed",
              db.GetCommands(500).Count(c => c.RoomID == nicu.RoomID && c.CommandType == "HumidifierOn" && c.Result == "Failed" &&
                                               c.Description.Contains("Cancelled")) == 1);

        // Rejected by the unit: Failed state, setpoint unchanged
        commands.Timing = EquipmentTiming.Instant;
        double setpoint = nicu.HVAC.TemperatureSetpoint;
        bool badSetpoint = commands.ChangeAsync(nicu, nicu.HVAC.DeviceID, "HVAC", "TemperatureSetpoint", "Temperature setpoint changed to 40.0 °C.",
                                                "done", c => c.SetTemperature(nicu, 40)).GetAwaiter().GetResult();
        Check("Invalid setpoint shows Failed and keeps the old value",
              !badSetpoint && nicu.HVAC.TemperatureSetpoint == setpoint &&
              commands.StateOf(nicu.RoomID, nicu.HVAC.DeviceID, true) == EquipmentState.Failed &&
              commands.FailureOf(nicu.RoomID, nicu.HVAC.DeviceID) != null && Logged("TemperatureSetpoint", "Failed") == 1);
        commands.ChangeAsync(nicu, nicu.HVAC.DeviceID, "HVAC", "TemperatureSetpoint", "Temperature setpoint changed to 23.0 °C.",
                             "done", c => c.SetTemperature(nicu, 23)).GetAwaiter().GetResult();
        Check("A successful command clears the Failed state",
              nicu.HVAC.TemperatureSetpoint == 23 && commands.StateOf(nicu.RoomID, nicu.HVAC.DeviceID, true) == EquipmentState.Running);

        // Role without permission: refused at once and logged, nothing pending
        monitor.Session = new UserSession(StaffRole.HealthcareAssistant);
        bool refused = commands.SwitchAsync(nicu, nicu.Dehumidifier.DeviceID, "Dehumidifier", true, "DehumidifierOn", c => c.SetDehumidifier(nicu, true)).GetAwaiter().GetResult();
        Check("Role without permission is refused at once",
              !refused && !nicu.Dehumidifier.IsOn && !commands.IsBusy(nicu.RoomID, nicu.Dehumidifier.DeviceID) &&
              steps.Any(e => e.Step == EquipmentCommandStep.Rejected) && Logged("DehumidifierOn", "Failed") == 1);
        monitor.Session = null;

        // Alarms are not delayed by equipment commands: a critical reading switches the alarm on in the same poll
        commands.Timing = new EquipmentTiming(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        Task<bool> slow = commands.SwitchAsync(nicu, nicu.Dehumidifier.DeviceID, "Dehumidifier", true, "DehumidifierOn", c => c.SetDehumidifier(nicu, true));
        Dictionary<(string RoomID, string DeviceID), double?> criticalFrame = ScriptedSource.NormalFrame(rooms);
        criticalFrame[(nicu.RoomID, "SMOKE-01")] = 40.0;
        source.Enqueue(criticalFrame);
        monitor.Poll();
        Check("Critical alarm is raised while a command is still pending",
              commands.IsBusy(nicu.RoomID, nicu.Dehumidifier.DeviceID) && monitor.Alarms.GetAlarmController(nicu.RoomID).IsOn);
        commands.CancelAll("test finished");
        slow.GetAwaiter().GetResult();
        source.Enqueue(ScriptedSource.NormalFrame(rooms));
        monitor.Poll();
    }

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
