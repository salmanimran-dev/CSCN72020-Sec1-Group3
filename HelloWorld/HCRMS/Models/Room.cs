using HCRMS.Models;
using System.Collections.Generic;

namespace HCRMS
{
    public class Room
    {
        public string RoomID { get; set; }
        public string RoomType { get; set; }

        public List<Sensor> Sensors { get; set; }

        // P18 - Environmental equipment controllers
        public HVACController HVAC { get; set; }
        public VentilationFanController Ventilation { get; set; }
        public HumidifierController Humidifier { get; set; }
        public DehumidifierController Dehumidifier { get; set; }

        // P32 - Medical equipment management
        public List<MedicalEquipment> MedicalDevices { get; set; }

        public Room(string id, string type)
        {
            RoomID = id;
            RoomType = type;

            Sensors = new List<Sensor>();

            // Existing environmental controllers
            HVAC = new HVACController("HVAC-01");
            Ventilation = new VentilationFanController("FAN-01");
            Humidifier = new HumidifierController("HUMID-CTRL-01");
            Dehumidifier = new DehumidifierController("DEHUMID-CTRL-01");

            // P32 - Simulated medical equipment
            MedicalDevices = new List<MedicalEquipment>
            {
                new MedicalEquipment(id + "-VENT-01", "Medical Ventilator"),
                new MedicalEquipment(id + "-MON-01", "Patient Monitor"),
                new MedicalEquipment(id + "-PUMP-01", "Infusion Pump")
            };
        }
    }
}