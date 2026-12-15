using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using HCRMS;
using HCRMS.Core;
using HCRMS.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ControllerTests;

[TestClass]
[DoNotParallelize]
public class UICoverageTests
{
    private static void RunUI(Action action)
    {
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure != null)
        {
            System.Runtime.ExceptionServices
                .ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    private static void Render(Control control)
    {
        control.Size = new Size(400, 150);
        control.CreateControl();

        using var bitmap = new Bitmap(400, 150);

        control.DrawToBitmap(
            bitmap,
            new Rectangle(0, 0, 400, 150));
    }

    private static void RaiseClick(Control control)
    {
        typeof(Control).GetMethod(
            "OnClick",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic)!
            .Invoke(control, new object[] { EventArgs.Empty });
    }

    [TestMethod]
    [DataRow(StaffRole.Nurse)]
    [DataRow(StaffRole.HealthcareAssistant)]
    [DataRow(StaffRole.Administrator)]
    public void RoleTileSelection(StaffRole role)
    {
        RunUI(() =>
        {
            using var tile = new RoleTile(role, "Test role");

            Assert.AreEqual(role, tile.Role);
            Assert.AreEqual("Test role", tile.Description);
            Assert.IsFalse(tile.Selected);

            tile.Selected = true;

            Assert.IsTrue(tile.Selected);
            Assert.AreEqual("Selected",
                tile.AccessibleDescription);

            Render(tile);

            tile.Selected = false;

            Assert.IsFalse(tile.Selected);
            Render(tile);
        });
    }

    [TestMethod]
    [DataRow("dashboard")]
    [DataRow("controls")]
    [DataRow("alarms")]
    [DataRow("history")]
    [DataRow("audit")]
    [DataRow("settings")]
    public void SidebarSelectsCorrectPage(string page)
    {
        RunUI(() =>
        {
            using var sidebar = new Sidebar();

            sidebar.Size = new Size(236, 800);
            sidebar.Select(page);

            var items = sidebar.Controls
                .OfType<NavItem>().ToList();

            Assert.HasCount(6, items);

            Assert.AreEqual(
                1, items.Count(x => x.Selected));

            Assert.AreEqual(page,
                items.Single(x => x.Selected).Key);

            string? requestedPage = null;

            sidebar.PageSelected += (_, key) =>
                requestedPage = key;

            RaiseClick(items.Single(x => x.Key == page));

            Assert.AreEqual(page, requestedPage);
        });
    }

    [TestMethod]
    [DataRow(StaffRole.Nurse)]
    [DataRow(StaffRole.HealthcareAssistant)]
    [DataRow(StaffRole.Administrator)]
    public void SidebarDisplaysSession(StaffRole role)
    {
        RunUI(() =>
        {
            using var sidebar = new Sidebar();

            sidebar.Size = new Size(236, 800);
            sidebar.ShowSession(new UserSession(role));

            sidebar.ShowSession(null);
            sidebar.ShowSession(new UserSession(role));

            Assert.IsFalse(sidebar.IsDisposed);
        });
    }

    [TestMethod]
    [DataRow(StaffRole.Nurse)]
    [DataRow(StaffRole.HealthcareAssistant)]
    [DataRow(StaffRole.Administrator)]
    public void SessionChipDisplaysRole(StaffRole role)
    {
        RunUI(() =>
        {
            using var chip = new SessionChip();

            var session = new UserSession(role);

            chip.ShowSession(session);

            StringAssert.Contains(
                chip.AccessibleName!,
                session.SessionTitle);

            Render(chip);

            chip.ShowSession(null);
            Render(chip);
        });
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void NavigationItemRendering(bool selected)
    {
        RunUI(() =>
        {
            using var item = new NavItem(
                "dashboard", "Dashboard");

            item.Selected = selected;

            Assert.AreEqual(selected, item.Selected);
            Assert.AreEqual("dashboard", item.Key);

            Render(item);
        });
    }

    [TestMethod]
    [DataRow(Keys.Enter)]
    [DataRow(Keys.Space)]
    [DataRow(Keys.Escape)]
    public void NavigationKeyboardInteraction(Keys key)
    {
        RunUI(() =>
        {
            using var item = new NavItem(
                "dashboard", "Dashboard");

            bool clicked = false;

            item.Click += (_, _) => clicked = true;

            var args = new KeyEventArgs(key);

            typeof(NavItem).GetMethod(
                "OnKeyDown",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic)!
                .Invoke(item, new object[] { args });

            bool expected =
                key == Keys.Enter || key == Keys.Space;

            Assert.AreEqual(expected, clicked);
            Assert.AreEqual(expected, args.Handled);
        });
    }

    [TestMethod]
    [DataRow("%RH", "% RH")]
    [DataRow("%O2", "% O₂")]
    [DataRow("V", "V")]
    [DataRow("Pa", "Pa")]
    [DataRow("ppm", "ppm")]
    [DataRow("AQI", "AQI")]
    [DataRow("°C", "°C")]
    public void SensorDisplayUnits(
        string input, string expected)
    {
        Assert.AreEqual(
            expected, SensorTile.DisplayUnit(input));
    }

    [TestMethod]
    [DataRow(220.0)]
    [DataRow(205.0)]
    [DataRow(190.0)]
    [DataRow(0.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void SensorTileDisplaysReading(double value)
    {
        RunUI(() =>
        {
            using var tile = new SensorTile();

            var sensor = new PowerSensor("POWER-01");

            sensor.UpdateValue(value);
            tile.ShowSensor(sensor);

            Assert.IsFalse(
                string.IsNullOrWhiteSpace(
                    tile.AccessibleName));

            if (!double.IsFinite(value))
            {
                StringAssert.Contains(
                    tile.AccessibleName!, "--");
            }

            Render(tile);
        });
    }

    [TestMethod]
    public void SensorTileRendersContinuousTrend()
    {
        RunUI(() =>
        {
            using var tile = new SensorTile();

            var sensor = new PowerSensor("POWER-01");
            sensor.UpdateValue(220);

            tile.ShowSensor(sensor,
                new double?[]
                {
                    215, 218, 220, 219,
                    221, 223, 220
                });

            Render(tile);
        });
    }

    [TestMethod]
    public void SensorTileRendersMissingReadings()
    {
        RunUI(() =>
        {
            using var tile = new SensorTile();

            var sensor = new PowerSensor("POWER-01");
            sensor.UpdateValue(220);

            tile.ShowSensor(sensor,
                new double?[]
                {
                    215, null, 220, null, 221
                });

            Render(tile);
        });
    }

    [TestMethod]
    public void SensorTileRendersFlatTrend()
    {
        RunUI(() =>
        {
            using var tile = new SensorTile();

            var sensor = new PowerSensor("POWER-01");
            sensor.UpdateValue(220);

            tile.ShowSensor(sensor,
                new double?[] { 220, 220, 220, 220 });

            Render(tile);
        });
    }

    [TestMethod]
    public void SensorTileRendersEmptyTrend()
    {
        RunUI(() =>
        {
            using var tile = new SensorTile();

            var sensor = new PowerSensor("POWER-01");

            tile.ShowSensor(
                sensor, Array.Empty<double?>());

            Render(tile);
        });
    }

    [TestMethod]
    [DataRow(0, 30, true)]
    [DataRow(1, 0, true)]
    [DataRow(1, 2, false)]
    [DataRow(2, 0, true)]
    [DataRow(2, 2, false)]
    [DataRow(3, 2, true)]
    [DataRow(3, 10, false)]
    [DataRow(99, 30, true)]
    public void DateFiltering(
        int filter, int daysAgo, bool expected)
    {
        DateTime date = DateTime.Now.AddDays(-daysAgo);

        Assert.AreEqual(expected,
            Lookup.InDateFilter(date, filter));
    }

    [TestMethod]
    public void TodayUsesTimeOnly()
    {
        DateTime date = DateTime.Today.AddHours(12);

        Assert.AreEqual("12:00:00", Lookup.When(date));
    }

    [TestMethod]
    public void OlderDateIncludesDate()
    {
        DateTime date = DateTime.Today
            .AddDays(-2).AddHours(12);

        Assert.AreEqual(
            date.ToString("MMM d  HH:mm:ss"),
            Lookup.When(date));
    }

    [TestMethod]
    [DataRow("Command Rejected")]
    [DataRow("Command Failed")]
    [DataRow("Action not allowed")]
    [DataRow("Incorrect access code")]
    [DataRow("Alarm acknowledged")]
    [DataRow("Alarm sounding")]
    [DataRow("Alarm stopped")]
    [DataRow("HVAC turned on")]
    [DataRow("HVAC turned off")]
    [DataRow("Threshold changed to 25")]
    [DataRow("Temperature set to 22")]
    [DataRow("Nurse signed in")]
    [DataRow("Nurse signed out")]
    [DataRow("Session locked")]
    [DataRow("Monitoring started")]
    [DataRow("Monitoring stopped")]
    [DataRow("Critical temperature")]
    [DataRow("Warning temperature")]
    [DataRow("Regular system message")]
    public void LogDescriptionFormatting(string message)
    {
        var cell = Lookup.Described(message);

        Assert.IsNotNull(cell);
    }
}