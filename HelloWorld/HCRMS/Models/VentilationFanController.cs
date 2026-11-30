
using System;

namespace HCRMS.Models
{
    public class VentilationFanController : Controller
    {
        public int FanSpeed { get; private set; }

        public VentilationFanController(string id) : base(id)
        {
            FanSpeed = 0;
        }

        public void SetFanSpeed(int speed)
        {
            // Simulated fan speed: 0 to 100%
            if (speed < 0 || speed > 100)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(speed),
                    "Fan speed must be between 0 and 100%.");
            }

            FanSpeed = speed;
        }
    }
}
