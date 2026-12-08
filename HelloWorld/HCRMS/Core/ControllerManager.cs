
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

        public void SetHVAC(Room room, bool isOn)
        {
            if (isOn)
                room.HVAC.TurnOn();
            else
                room.HVAC.TurnOff();

            LogCommand(room, room.HVAC.DeviceID,
                isOn ? "HVACOn" : "HVACOff",
                $"HVAC turned {(isOn ? "on" : "off")}.",
                "Success");
        }

        public void SetTemperature(Room room, double temperature)
        {
            room.HVAC.SetTemperature(temperature);

            LogCommand(room, room.HVAC.DeviceID,
                "TemperatureSetpoint",
                $"Temperature setpoint changed to {temperature:0.0} °C.",
                "Success");
        }

        public void SetVentilation(Room room, bool isOn)
        {
            if (isOn)
                room.Ventilation.TurnOn();
            else
                room.Ventilation.TurnOff();

            LogCommand(room, room.Ventilation.DeviceID,
                isOn ? "VentilationOn" : "VentilationOff",
                $"Ventilation turned {(isOn ? "on" : "off")}.",
                "Success");
        }

        public void SetFanSpeed(Room room, int speed)
        {
            room.Ventilation.SetFanSpeed(speed);

            LogCommand(room, room.Ventilation.DeviceID,
                "FanSpeedChange",
                $"Fan speed changed to {speed}%.",
                "Success");
        }

        public void SetHumidifier(Room room, bool isOn)
        {
            if (isOn)
                room.Humidifier.TurnOn();
            else
                room.Humidifier.TurnOff();

            LogCommand(room, room.Humidifier.DeviceID,
                isOn ? "HumidifierOn" : "HumidifierOff",
                $"Humidifier turned {(isOn ? "on" : "off")}.",
                "Success");
        }

        public void SetDehumidifier(Room room, bool isOn)
        {
            if (isOn)
                room.Dehumidifier.TurnOn();
            else
                room.Dehumidifier.TurnOff();

            LogCommand(room, room.Dehumidifier.DeviceID,
                isOn ? "DehumidifierOn" : "DehumidifierOff",
                $"Dehumidifier turned {(isOn ? "on" : "off")}.",
                "Success");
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
                "HMI user",
                result);

            database.LogEvent(
                room.RoomID,
                deviceId,
                command,
                details,
                "HMI user");
        }
    }
}
