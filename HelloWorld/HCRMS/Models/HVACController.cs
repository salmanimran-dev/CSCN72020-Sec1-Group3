
using System;

namespace HCRMS.Models
{
    public class HVACController : Controller
    {
        public double TemperatureSetpoint { get; private set; }

        public HVACController(string id) : base(id)
        {
            TemperatureSetpoint = 22.0;
        }

        public void SetTemperature(double temperature)
        {
            // Example limits for simulation
            if (double.IsNaN(temperature) ||
                double.IsInfinity(temperature) ||
                temperature < 16.0 ||
                temperature > 30.0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(temperature),
                    "Temperature must be between 16 and 30 degrees Celsius.");
            }

            TemperatureSetpoint = temperature;
        }
    }
}
