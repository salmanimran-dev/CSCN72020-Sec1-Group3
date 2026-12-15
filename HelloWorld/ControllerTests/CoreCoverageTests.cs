using HCRMS.Core;
using HCRMS.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ControllerTests;

[TestClass]
public class CoreCoverageTests
{
    [TestMethod]
    [DataRow(StaffRole.HealthcareAssistant, true, false, false, false)]
    [DataRow(StaffRole.Nurse, true, true, true, false)]
    [DataRow(StaffRole.Administrator, true, true, true, true)]
    public void RolePermissions(
        StaffRole role, bool view, bool alarm,
        bool control, bool edit)
    {
        var session = new UserSession(role);

        Assert.AreEqual(view,
            session.Can(Permission.ViewMonitoring));

        Assert.AreEqual(alarm,
            session.Can(Permission.AcknowledgeAlarms));

        Assert.AreEqual(control,
            session.Can(Permission.ControlEquipment));

        Assert.AreEqual(edit,
            session.Can(Permission.EditThresholds));
    }

    [TestMethod]
    [DataRow(StaffRole.Nurse, "N", "Nurse",
        "Nurse session", "Clinical staff",
        "Monitoring and equipment control")]
    [DataRow(StaffRole.HealthcareAssistant, "H",
        "Healthcare Assistant", "Assistant session",
        "Room monitoring", "View only")]
    [DataRow(StaffRole.Administrator, "A",
        "Administrator", "Admin session",
        "Administrator", "System configuration")]
    public void SessionDetails(
        StaffRole role, string initial, string name,
        string title, string group, string level)
    {
        var session = new UserSession(role);

        Assert.AreEqual(role, session.Role);
        Assert.AreEqual(initial, session.Initial);
        Assert.AreEqual(name, session.RoleName);
        Assert.AreEqual(title, session.SessionTitle);
        Assert.AreEqual(group, session.StaffGroup);
        Assert.AreEqual(level, session.AccessLevel);
    }

    [TestMethod]
    public void UnknownPermissionIsDenied()
    {
        Assert.IsFalse(AccessPolicy.Allows(
            StaffRole.Administrator, (Permission)999));
    }

    [TestMethod]
    [DataRow(0.0, "Critical")]
    [DataRow(199.99, "Critical")]
    [DataRow(200.0, "Warning")]
    [DataRow(209.99, "Warning")]
    [DataRow(210.0, "Normal")]
    [DataRow(220.0, "Normal")]
    [DataRow(229.99, "Normal")]
    [DataRow(230.0, "Warning")]
    [DataRow(249.99, "Warning")]
    [DataRow(250.0, "Critical")]
    [DataRow(300.0, "Critical")]
    [DataRow(-1.0, "Failed")]
    [DataRow(double.NaN, "Failed")]
    [DataRow(double.PositiveInfinity, "Failed")]
    [DataRow(double.NegativeInfinity, "Failed")]
    public void PowerSensorBoundaries(
        double value, string expected)
    {
        var sensor = new PowerSensor("POWER-TEST");

        sensor.UpdateValue(value);

        Assert.AreEqual(expected, sensor.Status);
    }

    [TestMethod]
    public void PowerSensorRecovers()
    {
        var sensor = new PowerSensor("POWER-TEST");

        sensor.UpdateValue(double.NaN);
        Assert.AreEqual("Failed", sensor.Status);

        sensor.UpdateValue(220);
        Assert.AreEqual("Normal", sensor.Status);
    }

    [TestMethod]
    public void EquipmentStartsOffline()
    {
        var equipment = new MedicalEquipment(
            "EQ-01", "Patient Monitor");

        Assert.IsFalse(equipment.IsOn);
        Assert.AreEqual("Offline", equipment.Status);
        Assert.AreEqual("Patient Monitor",
            equipment.EquipmentName);
    }

    [TestMethod]
    public void EquipmentTurnsOn()
    {
        var equipment = new MedicalEquipment(
            "EQ-01", "Patient Monitor");

        equipment.TurnOn();

        Assert.IsTrue(equipment.IsOn);
        Assert.AreEqual("Operational", equipment.Status);
    }

    [TestMethod]
    public void EquipmentTurnsOff()
    {
        var equipment = new MedicalEquipment(
            "EQ-01", "Patient Monitor");

        equipment.TurnOn();
        equipment.TurnOff();

        Assert.IsFalse(equipment.IsOn);
        Assert.AreEqual("Offline", equipment.Status);
    }

    [TestMethod]
    public void EquipmentRepeatedCommands()
    {
        var equipment = new MedicalEquipment(
            "EQ-01", "Patient Monitor");

        equipment.TurnOn();
        equipment.TurnOn();

        Assert.IsTrue(equipment.IsOn);

        equipment.TurnOff();
        equipment.TurnOff();

        Assert.IsFalse(equipment.IsOn);
        Assert.AreEqual("Offline", equipment.Status);
    }

    [TestMethod]
    [DataRow("", "Monitor")]
    [DataRow(" ", "Monitor")]
    [DataRow("EQ-01", "")]
    [DataRow("EQ-01", " ")]
    public void EquipmentRejectsInvalidInput(
        string id, string name)
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            new MedicalEquipment(id, name));
    }
}
