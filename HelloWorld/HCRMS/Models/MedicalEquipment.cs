using System;

namespace HCRMS.Models
{
    // P32 - Simulated medical equipment management
    public class MedicalEquipment : Device
    {
        public string EquipmentName { get; }
        public bool IsOn { get; private set; }

        public MedicalEquipment(string id, string name)
            : base(id)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Equipment ID is required.");

            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Equipment name is required.");

            EquipmentName = name;
            IsOn = false;
            Status = "Offline";
        }

        public void TurnOn()
        {
            IsOn = true;
            Status = "Operational";
        }

        public void TurnOff()
        {
            IsOn = false;
            Status = "Offline";
        }
    }
}