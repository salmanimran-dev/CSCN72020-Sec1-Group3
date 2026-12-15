using HCRMS.Core;
using HCRMS.Models;

namespace HCRMS
{
    // Figma "01 Clinical dashboard": room overview counts, the selected room's sensors and
    // the active alerts for all rooms with acknowledgement.
    internal sealed class DashboardPage : PageBase
    {
        private readonly StatTile roomsTile = new StatTile("Rooms monitored");
        private readonly StatTile sensorsTile = new StatTile("Active sensors");
        private readonly StatTile alertsTile = new StatTile("Active alerts");
        private readonly StatTile criticalTile = new StatTile("Critical alerts");
        private readonly Label roomTitle;
        private readonly List<FlatButton> roomLinks = new List<FlatButton>();
        private readonly TableLayoutPanel sensorGrid;
        private readonly List<SensorTile> tiles = new List<SensorTile>();
        private readonly DataTable alerts = new DataTable();
        private readonly FlatButton acknowledge;

        public DashboardPage(AppState state) : base(state)
        {
            SetMinimumContent(1060, 820);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Theme.Canvas
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(100) + S(24)));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(118) * 2 + S(20) + S(24)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            layout.Controls.Add(Ui.PageHeading("Room overview", "Monitor environmental conditions across clinical rooms."), 0, 0);

            // Overview counts
            TableLayoutPanel stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, S(24)) };
            StatTile[] statTiles = { roomsTile, sensorsTile, alertsTile, criticalTile };
            for (int i = 0; i < statTiles.Length; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
                statTiles[i].Margin = new Padding(i == 0 ? 0 : S(10), 0, i == 3 ? 0 : S(10), 0);
                stats.Controls.Add(statTiles[i], i, 0);
            }
            layout.Controls.Add(stats, 0, 1);

            // Room title and room links
            Panel roomHeader = new Panel { Dock = DockStyle.Fill, Height = S(40), BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, S(8)) };
            roomTitle = Ui.Label("", Theme.Px(18, FontStyle.Bold), Theme.Text);
            roomHeader.Controls.Add(roomTitle);
            for (int i = 0; i < State.Rooms.Count; i++)
            {
                int index = i;
                FlatButton link = new FlatButton(State.Rooms[i].RoomID, ButtonKind.Link) { Font = Theme.Px(12, FontStyle.Bold), Height = S(28) };
                link.FitToText();
                link.Click += (_, _) => State.RoomIndex = index;
                roomLinks.Add(link);
                roomHeader.Controls.Add(link);
            }
            roomHeader.Layout += (_, _) =>
            {
                roomTitle.Location = new Point(0, (roomHeader.Height - roomTitle.Height) / 2);
                int x = roomHeader.Width;
                for (int i = roomLinks.Count - 1; i >= 0; i--)
                {
                    x -= roomLinks[i].Width;
                    roomLinks[i].Location = new Point(x, (roomHeader.Height - roomLinks[i].Height) / 2);
                    x -= S(8);
                }
            };
            layout.Controls.Add(roomHeader, 0, 2);

            // Sensor tiles: four per row, as in the Figma
            sensorGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, S(24)) };
            for (int i = 0; i < 4; i++)
                sensorGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            sensorGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            sensorGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.Controls.Add(sensorGrid, 0, 3);

            // Active alerts
            CardPanel alertCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(S(20), S(16), S(20), S(12)), Margin = new Padding(0), MinimumSize = new Size(0, S(220)) };
            Label alertTitle = Ui.Label("Active alerts", Theme.Px(15, FontStyle.Bold), Theme.Text);
            alertTitle.Dock = DockStyle.Top;
            alertTitle.Padding = new Padding(0, 0, 0, S(6));
            acknowledge = new FlatButton("Acknowledge alert", ButtonKind.Primary) { Size = new Size(S(160), S(34)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            acknowledge.Click += (_, _) => AcknowledgeSelected();
            alerts.Dock = DockStyle.Fill;
            alerts.UppercaseHeader = true;
            alerts.HeaderBackground = false;
            alerts.RowHeightPx = 36;
            alerts.EmptyText = "No active alerts in any room.";
            alerts.SetColumns(
                new TableColumn("Time", 1f),
                new TableColumn("Room", 1f),
                new TableColumn("Sensor", 1.4f),
                new TableColumn("Reading", 1.2f),
                new TableColumn("Status", 3f));
            alerts.SelectionChanged += (_, _) => UpdateAcknowledge();
            alerts.RowActivated += (_, _) => AcknowledgeSelected();
            alertCard.Controls.Add(alerts);
            alertCard.Controls.Add(alertTitle);
            alertCard.Controls.Add(acknowledge);
            acknowledge.BringToFront();
            alertCard.Layout += (_, _) => acknowledge.Location = new Point(alertCard.Width - S(20) - acknowledge.Width, S(10));
            layout.Controls.Add(alertCard, 0, 4);

            Controls.Add(layout);

            State.RoomChanged += (_, _) => { if (Visible) BuildTiles(); };
        }

        public override void OnShown()
        {
            BuildTiles();
            OnDataUpdated();
        }

        public override void OnSessionChanged() => UpdateAcknowledge();

        // Seven tiles for the selected room (the app's real sensors)
        private void BuildTiles()
        {
            Room room = State.Room;
            roomTitle.Text = AppState.RoomLabel(room);
            for (int i = 0; i < roomLinks.Count; i++)
            {
                roomLinks[i].ForeColor = Theme.Action;
                roomLinks[i].Font = Theme.Px(12, i == State.RoomIndex ? FontStyle.Bold | FontStyle.Underline : FontStyle.Bold);
            }

            if (tiles.Count != room.Sensors.Count)
            {
                sensorGrid.SuspendLayout();
                foreach (SensorTile tile in tiles)
                    tile.Dispose();
                tiles.Clear();
                for (int i = 0; i < room.Sensors.Count; i++)
                {
                    SensorTile tile = new SensorTile { Margin = new Padding(i % 4 == 0 ? 0 : S(10), i < 4 ? 0 : S(10), i % 4 == 3 ? 0 : S(10), i < 4 ? S(10) : 0) };
                    tiles.Add(tile);
                    sensorGrid.Controls.Add(tile, i % 4, i / 4);
                }
                sensorGrid.ResumeLayout(true);
            }

            for (int i = 0; i < tiles.Count; i++)
                tiles[i].ShowSensor(room.Sensors[i], State.Recent(room.RoomID, room.Sensors[i].DeviceID));
        }

        public override void OnDataUpdated()
        {
            Room room = State.Room;
            for (int i = 0; i < tiles.Count && i < room.Sensors.Count; i++)
                tiles[i].ShowSensor(room.Sensors[i], State.Recent(room.RoomID, room.Sensors[i].DeviceID));

            IReadOnlyList<SensorAlert> active = State.Monitor.ActiveAlerts;
            int critical = active.Count(a => a.Level == "Critical");
            int sensors = State.Rooms.Sum(r => r.Sensors.Count(s => s.Status != "Failed"));

            roomsTile.SetValue(State.Rooms.Count, Theme.Action);
            sensorsTile.SetValue(sensors, Theme.Action);
            alertsTile.SetValue(active.Count, active.Count > 0 ? Theme.Warning : Theme.Text);
            criticalTile.SetValue(critical, critical > 0 ? Theme.Critical : Theme.Text);

            // Most serious first, then newest first
            var ordered = active
                .OrderBy(a => a.Level == "Critical" ? 0 : a.Level == "Failed" ? 1 : 2)
                .ThenByDescending(a => a.Timestamp)
                .ToList();

            alerts.SetRows(ordered.Select(a =>
            {
                Color colour = Theme.ForStatus(a.Level);
                return new TableRow(
                    new TableCell(a.Timestamp.ToString("HH:mm:ss"), colour),
                    new TableCell(a.RoomID, colour),
                    new TableCell(a.SensorName, colour),
                    new TableCell(Lookup.Reading(State, a.RoomID, a.DeviceID, a.Value), colour),
                    new TableCell(Theme.StatusText(a.Level), colour, bold: true))
                { Tag = a, Key = a.AlarmID ?? (object)$"{a.RoomID}|{a.DeviceID}|{a.Timestamp.Ticks}" };
            }).ToList());

            if (alerts.SelectedRow == null && alerts.RowCount > 0)
                alerts.SelectIndex(0);

            UpdateAcknowledge();
        }

        private void UpdateAcknowledge()
        {
            acknowledge.Enabled = alerts.SelectedRow != null && State.Can(Permission.AcknowledgeAlarms);
            acknowledge.AccessibleDescription = State.Can(Permission.AcknowledgeAlarms)
                ? "Acknowledges the selected alert"
                : "Only nurses and administrators can acknowledge alerts";
        }

        // Acknowledges the selected alert through AlarmManager (saved with its time, FR-07)
        private void AcknowledgeSelected()
        {
            if (alerts.SelectedRow?.Tag is not SensorAlert alert)
                return;

            string? error = TryRun(() => State.Monitor.Acknowledge(alert));
            if (error != null)
                MessageBox.Show(error, "Acknowledge alert", MessageBoxButtons.OK, MessageBoxIcon.Information);

            OnDataUpdated();
        }
    }
}
