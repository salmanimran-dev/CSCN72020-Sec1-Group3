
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

        public Room(string id, string type)
        {
            RoomID = id;
            RoomType = type;

            Sensors = new List<Sensor>();

            // Each room receives its own independent controllers.
            HVAC = new HVACController("HVAC-01");
            Ventilation = new VentilationFanController("FAN-01");
            Humidifier = new HumidifierController("HUMID-CTRL-01");
            Dehumidifier = new DehumidifierController("DEHUMID-CTRL-01");
        }
    }
}
