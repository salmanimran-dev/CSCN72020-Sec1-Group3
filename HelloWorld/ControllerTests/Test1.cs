
using Microsoft.VisualStudio.TestTools.UnitTesting;
using HCRMS.Models;
using System;

namespace ControllerTests
{
    [TestClass]
    public sealed class Test1
    {
        [TestMethod]
        public void HVAC_TurnOnAndOff_Works()
        {
            var hvac = new HVACController("HVAC-01");

            hvac.TurnOn();
            Assert.IsTrue(hvac.IsOn);

            hvac.TurnOff();
            Assert.IsFalse(hvac.IsOn);
        }

        [TestMethod]
        public void HVAC_ValidTemperature_Works()
        {
            var hvac = new HVACController("HVAC-01");

            hvac.SetTemperature(24.0);

            Assert.AreEqual(24.0, hvac.TemperatureSetpoint);
        }

        [TestMethod]
        public void HVAC_InvalidTemperature_ThrowsException()
        {
            var hvac = new HVACController("HVAC-01");

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => hvac.SetTemperature(35.0));
        }

        [TestMethod]
        public void Fan_TurnOnAndOff_Works()
        {
            var fan = new VentilationFanController("FAN-01");

            fan.TurnOn();
            Assert.IsTrue(fan.IsOn);

            fan.TurnOff();
            Assert.IsFalse(fan.IsOn);
        }

        [TestMethod]
        public void Fan_ValidSpeed_Works()
        {
            var fan = new VentilationFanController("FAN-01");

            fan.SetFanSpeed(75);

            Assert.AreEqual(75, fan.FanSpeed);
        }

        [TestMethod]
        public void Fan_InvalidSpeed_ThrowsException()
        {
            var fan = new VentilationFanController("FAN-01");

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => fan.SetFanSpeed(120));
        }
    }
}
