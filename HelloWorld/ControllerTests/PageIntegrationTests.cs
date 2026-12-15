using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Linq;
using System.Windows.Forms;
using HCRMS;
using HCRMS.Core;
using HCRMS.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ControllerTests;

[TestClass]
[DoNotParallelize]
public class PageIntegrationTests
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
                .ExceptionDispatchInfo
                .Capture(failure).Throw();
        }
    }

    private static void WithState(
        StaffRole role,
        Action<AppState> action)
    {
        RunUI(() =>
        {
            string path = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid() + ".db");

            var rooms = RoomFactory.CreateDefaultRooms();
            var database = new DatabaseManager(path);
            var source = new SimulatedReadingSource(rooms, 42);

            var monitor = new ScadaMonitor(
                rooms, source, database);

            try
            {
                monitor.Start();
                monitor.Session = new UserSession(role);

                var state = new AppState(
                    monitor, database, source.Description);

                monitor.Poll();
                state.RecordReadings();

                action(state);
            }
            finally
            {
                monitor.Stop();

                Microsoft.Data.Sqlite.SqliteConnection
                    .ClearAllPools();

                foreach (string suffix in
                    new[] { "", "-wal", "-shm" })
                {
                    if (File.Exists(path + suffix))
                        File.Delete(path + suffix);
                }
            }
        });
    }

    private static PageBase CreatePage(
        string name, AppState state)
    {
        return name switch
        {
            "dashboard" => new DashboardPage(state),
            "controls" => new ControlsPage(state),
            "alarms" => new AlarmHistoryPage(state),
            "history" => new HistoricalDataPage(state),
            "audit" => new AuditLogsPage(state),
            "settings" => new SettingsPage(state),
            _ => throw new ArgumentException(name)
        };
    }

    private static void Render(Control control)
    {
        control.PerformLayout();
        control.CreateControl();

        using var bitmap = new Bitmap(
            control.Width, control.Height);

        control.DrawToBitmap(
            bitmap, control.ClientRectangle);
    }

    private static void Click(Control control)
    {
        typeof(Control).GetMethod(
            "OnClick",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic)!
            .Invoke(control, new object[] { EventArgs.Empty });
    }

    private static System.Collections.Generic
        .IEnumerable<Control> Children(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;

            foreach (var nested in Children(child))
                yield return nested;
        }
    }

    [TestMethod]
    [DataRow("dashboard", StaffRole.Nurse)]
    [DataRow("dashboard", StaffRole.HealthcareAssistant)]
    [DataRow("dashboard", StaffRole.Administrator)]
    [DataRow("controls", StaffRole.Nurse)]
    [DataRow("controls", StaffRole.HealthcareAssistant)]
    [DataRow("controls", StaffRole.Administrator)]
    [DataRow("alarms", StaffRole.Nurse)]
    [DataRow("alarms", StaffRole.HealthcareAssistant)]
    [DataRow("alarms", StaffRole.Administrator)]
    [DataRow("history", StaffRole.Nurse)]
    [DataRow("history", StaffRole.HealthcareAssistant)]
    [DataRow("history", StaffRole.Administrator)]
    [DataRow("audit", StaffRole.Nurse)]
    [DataRow("audit", StaffRole.HealthcareAssistant)]
    [DataRow("audit", StaffRole.Administrator)]
    [DataRow("settings", StaffRole.Nurse)]
    [DataRow("settings", StaffRole.HealthcareAssistant)]
    [DataRow("settings", StaffRole.Administrator)]
    public void PageLifecycle(
        string name, StaffRole role)
    {
        WithState(role, state =>
        {
            using var page = CreatePage(name, state);

            page.Size = new Size(1400, 1000);

            page.OnShown();
            page.OnSessionChanged();
            page.OnDataUpdated();

            Assert.IsTrue(page.Controls.Count > 0);

            Render(page);

            for (int room = 0; room < state.Rooms.Count; room++)
            {
                state.RoomIndex = room;

                state.Monitor.Poll();
                state.RecordReadings();

                page.OnShown();
                page.OnDataUpdated();

                Assert.AreEqual(room, state.RoomIndex);
                Assert.IsFalse(page.IsDisposed);

                Render(page);
            }

            state.Monitor.Session = null;
            page.OnSessionChanged();

            Render(page);
        });
    }

    [TestMethod]
    [DataRow("dashboard")]
    [DataRow("controls")]
    [DataRow("alarms")]
    [DataRow("history")]
    [DataRow("audit")]
    [DataRow("settings")]
    public void PageHandlesWindowResize(string name)
    {
        WithState(StaffRole.Administrator, state =>
        {
            using var page = CreatePage(name, state);

            page.OnShown();

            foreach (var size in new[]
            {
                new Size(1400, 1000),
                new Size(1100, 850),
                new Size(900, 650)
            })
            {
                page.Size = size;
                Render(page);

                Assert.AreEqual(size, page.Size);
                Assert.IsTrue(page.AutoScroll);
            }
        });
    }

    [TestMethod]
    [DataRow(StaffRole.Nurse)]
    [DataRow(StaffRole.HealthcareAssistant)]
    [DataRow(StaffRole.Administrator)]
    public void SettingsTabsWork(StaffRole role)
    {
        WithState(role, state =>
        {
            using var page = new SettingsPage(state);

            page.Size = new Size(1400, 1000);
            page.OnShown();

            page.ShowThresholdTab();
            page.OnSessionChanged();
            Render(page);

            page.ShowGeneralTab();
            Render(page);

            page.ShowThresholdTab();

            state.RoomIndex = 1;
            page.OnShown();

            Render(page);

            Assert.IsFalse(page.IsDisposed);
        });
    }

    [TestMethod]
    public void RoomSelectionClampsInvalidIndexes()
    {
        WithState(StaffRole.Nurse, state =>
        {
            state.RoomIndex = -100;
            Assert.AreEqual(0, state.RoomIndex);

            state.RoomIndex = 100;
            Assert.AreEqual(
                state.Rooms.Count - 1, state.RoomIndex);
        });
    }

    [TestMethod]
    public void RoomChangedOnlyWhenSelectionChanges()
    {
        WithState(StaffRole.Nurse, state =>
        {
            int changes = 0;

            state.RoomChanged += (_, _) => changes++;

            state.RoomIndex = 0;
            Assert.AreEqual(0, changes);

            state.RoomIndex = 1;
            Assert.AreEqual(1, changes);

            state.RoomIndex = 1;
            Assert.AreEqual(1, changes);

            state.RoomIndex = 2;
            Assert.AreEqual(2, changes);
        });
    }

    [TestMethod]
    public void NavigationRequestRaisesCorrectEvent()
    {
        WithState(StaffRole.Nurse, state =>
        {
            string? requested = null;

            state.NavigationRequested +=
                (_, page) => requested = page;

            foreach (string page in new[]
            {
                "dashboard", "controls", "alarms",
                "history", "audit", "settings"
            })
            {
                state.Navigate(page);
                Assert.AreEqual(page, requested);
            }
        });
    }

    [TestMethod]
    public void SignOutRequestRaisesEvent()
    {
        WithState(StaffRole.Nurse, state =>
        {
            int requests = 0;

            state.SignOutRequested +=
                (_, _) => requests++;

            state.RequestSignOut();

            Assert.AreEqual(1, requests);
        });
    }

    [TestMethod]
    public void RecentReadingsRemainWithinLimit()
    {
        WithState(StaffRole.Nurse, state =>
        {
            for (int i = 0; i < 160; i++)
                state.RecordReadings();

            foreach (var room in state.Rooms)
            {
                foreach (var sensor in room.Sensors)
                {
                    var values = state.Recent(
                        room.RoomID, sensor.DeviceID);

                    Assert.AreEqual(
                        AppState.RecentCount, values.Count);
                }
            }
        });
    }

    [TestMethod]
    public void UnknownSensorReturnsEmptyHistory()
    {
        WithState(StaffRole.Nurse, state =>
        {
            Assert.HasCount(0,
                state.Recent("UNKNOWN", "UNKNOWN"));
        });
    }

    [TestMethod]
    public void DashboardRoomButtonsChangeRoom()
    {
        WithState(StaffRole.Nurse, state =>
        {
            using var page = new DashboardPage(state);

            page.Size = new Size(1400, 1000);
            page.OnShown();

            for (int i = 0; i < state.Rooms.Count; i++)
            {
                var button = Children(page)
                    .OfType<FlatButton>()
                    .First(x => x.Text ==
                        state.Rooms[i].RoomID);

                Click(button);

                Assert.AreEqual(i, state.RoomIndex);
            }
        });
    }

    [TestMethod]
    public void AuditLogTabsAndFilters()
    {
        WithState(StaffRole.Administrator, state =>
        {
            using var page = new AuditLogsPage(state);

            page.Size = new Size(1400, 1000);
            page.OnShown();

            var tabs = Children(page)
                .OfType<SegmentedControl>().First();

            tabs.SelectedIndex = 1;
            Assert.AreEqual(1, tabs.SelectedIndex);

            page.OnDataUpdated();
            Render(page);

            tabs.SelectedIndex = 0;
            Assert.AreEqual(0, tabs.SelectedIndex);

            page.OnDataUpdated();
            Render(page);
        });
    }

    [TestMethod]
    public void HistoricalDataRanges()
    {
        WithState(StaffRole.Nurse, state =>
        {
            using var page = new HistoricalDataPage(state);

            page.Size = new Size(1400, 1000);
            page.OnShown();

            var range = Children(page)
                .OfType<SegmentedControl>().First();

            var apply = Children(page)
                .OfType<FlatButton>()
                .First(x => x.Text == "Apply filters");

            for (int i = 0; i < 3; i++)
            {
                range.SelectedIndex = i;
                Click(apply);

                page.OnDataUpdated();
                Render(page);

                Assert.AreEqual(i, range.SelectedIndex);
            }
        });
    }

    [TestMethod]
    public void AlarmHistoryClearFilters()
    {
        WithState(StaffRole.Nurse, state =>
        {
            using var page = new AlarmHistoryPage(state);

            page.Size = new Size(1400, 1000);
            page.OnShown();

            var filters = Children(page)
                .OfType<SelectBox>().ToList();

            foreach (var filter in filters)
                filter.SelectedIndex = 1;

            var clear = Children(page)
                .OfType<FlatButton>()
                .First(x => x.Text == "Clear filters");

            Click(clear);

            foreach (var filter in filters)
                Assert.AreEqual(0, filter.SelectedIndex);

            Render(page);
        });
    }

    [TestMethod]
    [DataRow(StaffRole.Nurse)]
    [DataRow(StaffRole.HealthcareAssistant)]
    [DataRow(StaffRole.Administrator)]
    public void LoginPageReset(StaffRole role)
    {
        RunUI(() =>
        {
            using var page = new SignInPage();

            page.Size = new Size(1400, 900);

            page.Reset(null);
            Render(page);

            page.Reset(role);
            Render(page);

            page.Reset(null);

            Assert.IsFalse(page.IsDisposed);
        });
    }
}