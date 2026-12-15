using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS.Core
{
    public class ControllerManager
    {
        private readonly DatabaseManager database;

        public ControllerManager(DatabaseManager database)
        {
            this.database = database;
        }

        // Figma redesign - the signed-in staff member. Commands check their role here,
        // not only in the UI. Null means no sign-in is in use (tests, tools).
        public UserSession? Session { get; set; }

        private string Actor => Session?.RoleName ?? "HMI user";

        public void SetHVAC(Room room, bool isOn)
        {
            Run(room, room.HVAC.DeviceID, isOn ? "HVACOn" : "HVACOff",
                $"HVAC turned {(isOn ? "on" : "off")}.", () =>
                {
                    if (isOn)
                        room.HVAC.TurnOn();
                    else
                        room.HVAC.TurnOff();
                });
        }

        public void SetTemperature(Room room, double temperature)
        {
            Run(room, room.HVAC.DeviceID, "TemperatureSetpoint",
                $"Temperature setpoint changed to {temperature:0.0} °C.",
                () => room.HVAC.SetTemperature(temperature));
        }

        public void SetVentilation(Room room, bool isOn)
        {
            Run(room, room.Ventilation.DeviceID, isOn ? "VentilationOn" : "VentilationOff",
                $"Ventilation turned {(isOn ? "on" : "off")}.", () =>
                {
                    if (isOn)
                        room.Ventilation.TurnOn();
                    else
                        room.Ventilation.TurnOff();
                });
        }

        public void SetFanSpeed(Room room, int speed)
        {
            Run(room, room.Ventilation.DeviceID, "FanSpeedChange",
                $"Fan speed changed to {speed}%.",
                () => room.Ventilation.SetFanSpeed(speed));
        }

        public void SetHumidifier(Room room, bool isOn)
        {
            Run(room, room.Humidifier.DeviceID, isOn ? "HumidifierOn" : "HumidifierOff",
                $"Humidifier turned {(isOn ? "on" : "off")}.", () =>
                {
                    if (isOn)
                        room.Humidifier.TurnOn();
                    else
                        room.Humidifier.TurnOff();
                });
        }

        public void SetDehumidifier(Room room, bool isOn)
        {
            Run(room, room.Dehumidifier.DeviceID, isOn ? "DehumidifierOn" : "DehumidifierOff",
                $"Dehumidifier turned {(isOn ? "on" : "off")}.", () =>
                {
                    if (isOn)
                        room.Dehumidifier.TurnOn();
                    else
                        room.Dehumidifier.TurnOff();
                });
        }

        // P32 - Simulated medical equipment, now logged like the other equipment
        public void SetMedicalEquipment(Room room, MedicalEquipment equipment, bool isOn)
        {
            Run(room, equipment.DeviceID, isOn ? "MedicalEquipmentOn" : "MedicalEquipmentOff",
                $"{equipment.EquipmentName} turned {(isOn ? "on" : "off")}.", () =>
                {
                    if (isOn)
                        equipment.TurnOn();
                    else
                        equipment.TurnOff();
                });
        }

        // Runs one command: checks the role, changes the equipment, then logs the result.
        // A rejected or failed command is logged as Failed and the equipment keeps its last state.
        private void Run(Room room, string deviceId, string command, string details, Action change)
        {
            if (Session != null && !Session.Can(Permission.ControlEquipment))
            {
                string message = $"{Session.RoleName} is not allowed to control equipment.";
                LogCommand(room, deviceId, command, $"{details} Rejected: {message}", "Failed");
                throw new PermissionDeniedException(message);
            }

            try
            {
                change();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                LogCommand(room, deviceId, command, $"{details} Failed: {ex.Message}", "Failed");
                throw;
            }

            LogCommand(room, deviceId, command, details, "Success");
        }

        // Logs a command that never reached the equipment (for example, cancelled at sign-out
        // before the equipment confirmed it); the equipment keeps its last state
        public void LogFailed(Room room, string deviceId, string command, string details)
        {
            LogCommand(room, deviceId, command, details, "Failed");
        }

        private void LogCommand(
            Room room,
            string deviceId,
            string command,
            string details,
            string result)
        {
            database.LogCommand(
                room.RoomID,
                deviceId,
                command,
                details,
                Actor,
                result);

            database.LogEvent(
                room.RoomID,
                deviceId,
                command,
                details,
                Actor);
        }
    }
}
