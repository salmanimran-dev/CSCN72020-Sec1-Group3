using HCRMS;
using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace ControllerTests
{
    [TestClass]
    public sealed class Test1
    {
        private DatabaseManager database = null!;
        private ControllerManager manager = null!;
        private string databasePath = null!;

        [TestInitialize]
        public void Setup()
        {
            databasePath = Path.Combine(
                Path.GetTempPath(),
                $"HCRMS_ControllerTests_{Guid.NewGuid():N}.db");

            database = new DatabaseManager(databasePath);

            Assert.IsTrue(database.Initialize());

            manager = new ControllerManager(database);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (File.Exists(databasePath))
                File.Delete(databasePath);
        }

        // HVAC tests

        [TestMethod]
        public void HVAC_TurnOnAndOff_Works()
        {
            var room = new Room("ICU-01", "ICU");

            manager.SetHVAC(room, true);
            Assert.IsTrue(room.HVAC.IsOn);

            manager.SetHVAC(room, false);
            Assert.IsFalse(room.HVAC.IsOn);
        }

        [TestMethod]
        public void HVAC_ValidTemperature_Works()
        {
            var room = new Room("ICU-01", "ICU");

            manager.SetTemperature(room, 24.0);

            Assert.AreEqual(24.0, room.HVAC.TemperatureSetpoint);
        }

        [TestMethod]
        public void HVAC_InvalidTemperature_ThrowsException()
        {
            var room = new Room("ICU-01", "ICU");

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => manager.SetTemperature(room, 35.0));
        }

        // Ventilation tests

        [TestMethod]
        public void Fan_TurnOnAndOff_Works()
        {
            var room = new Room("ICU-01", "ICU");

            manager.SetVentilation(room, true);
            Assert.IsTrue(room.Ventilation.IsOn);

            manager.SetVentilation(room, false);
            Assert.IsFalse(room.Ventilation.IsOn);
        }

        [TestMethod]
        public void Fan_ValidSpeed_Works()
        {
            var room = new Room("ICU-01", "ICU");

            manager.SetFanSpeed(room, 75);

            Assert.AreEqual(75, room.Ventilation.FanSpeed);
        }

        [TestMethod]
        public void Fan_InvalidSpeed_ThrowsException()
        {
            var room = new Room("ICU-01", "ICU");

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => manager.SetFanSpeed(room, 120));
        }

        // Humidity controller tests

        [TestMethod]
        public void Humidifier_TurnOnAndOff_Works()
        {
            var room = new Room("NICU-01", "NICU");

            manager.SetHumidifier(room, true);
            Assert.IsTrue(room.Humidifier.IsOn);

            manager.SetHumidifier(room, false);
            Assert.IsFalse(room.Humidifier.IsOn);
        }

        [TestMethod]
        public void Dehumidifier_TurnOnAndOff_Works()
        {
            var room = new Room("OR-01", "OR");

            manager.SetDehumidifier(room, true);
            Assert.IsTrue(room.Dehumidifier.IsOn);

            manager.SetDehumidifier(room, false);
            Assert.IsFalse(room.Dehumidifier.IsOn);
        }

        // Room independence test

        [TestMethod]
        public void Rooms_MaintainIndependentControllerStates()
        {
            var icu = new Room("ICU-01", "ICU");
            var nicu = new Room("NICU-01", "NICU");

            manager.SetHVAC(icu, true);
            manager.SetTemperature(icu, 25.0);

            Assert.IsTrue(icu.HVAC.IsOn);
            Assert.IsFalse(nicu.HVAC.IsOn);

            Assert.AreEqual(25.0, icu.HVAC.TemperatureSetpoint);
            Assert.AreEqual(22.0, nicu.HVAC.TemperatureSetpoint);
        }

        // Command and Event Log integration tests

        [TestMethod]
        public void ControllerActions_CreateCommandAndEventLogs()
        {
            var room = new Room("ICU-01", "ICU");

            manager.SetHVAC(room, true);
            manager.SetTemperature(room, 24.0);
            manager.SetVentilation(room, true);
            manager.SetFanSpeed(room, 60);
            manager.SetHumidifier(room, true);
            manager.SetDehumidifier(room, true);

            var commands = database.GetCommands();
            var events = database.GetEvents();

            Assert.AreEqual(6, commands.Count);
            Assert.AreEqual(6, events.Count);

            Assert.IsTrue(commands.Any(
                c => c.CommandType == "HVACOn"));

            Assert.IsTrue(commands.Any(
                c => c.CommandType == "TemperatureSetpoint"));

            Assert.IsTrue(commands.Any(
                c => c.CommandType == "FanSpeedChange"));

            Assert.IsTrue(events.Any(
                e => e.EventType == "HumidifierOn"));

            Assert.IsTrue(events.Any(
                e => e.EventType == "DehumidifierOn"));

            Assert.IsTrue(commands.All(
                c => c.Result == "Success"));
        }
    }
}
