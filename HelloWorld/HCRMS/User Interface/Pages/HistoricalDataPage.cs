using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // Figma "06 Historical data" (P19, FR-06): pick room, sensor and range, apply,
    // then see summary values, the trend with warning and critical bands, and recent readings.
    internal sealed class HistoricalDataPage : PageBase
    {
        private static readonly (string Name, string Short, TimeSpan Span)[] Ranges =
        {
            ("5 min", "Last 5 minutes", TimeSpan.FromMinutes(5)),
            ("1 hour", "Last 1 hour", TimeSpan.FromHours(1)),
            ("24 hours", "Last 24 hours", TimeSpan.FromHours(24))
        };

        private readonly SelectBox roomSelect = new SelectBox();
        private readonly SelectBox sensorSelect = new SelectBox();
        private readonly SegmentedControl rangeSelect = new SegmentedControl("5 min", "1 hour", "24 hours");
        private readonly StatTile latestTile = new StatTile("Latest reading");
        private readonly StatTile minimumTile = new StatTile("Minimum");
        private readonly StatTile maximumTile = new StatTile("Maximum");
        private readonly StatTile averageTile = new StatTile("Average");
        private readonly Label chartTitle;
        private readonly Label chartSubtitle;
        private readonly TrendChart chart = new TrendChart();
        private readonly DataTable recent = new DataTable();

        // Applied filters (the pickers only take effect when Apply filters is pressed)
        private int appliedRoom;
        private int appliedSensor;
        private int appliedRange = 1;

        private bool hasOpenedBefore = false;

        public HistoricalDataPage(AppState state) : base(state)
        {
            SetMinimumContent(1060, 900);

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Theme.Canvas };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(68) + S(20)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(92) + S(20)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));

            layout.Controls.Add(Ui.PageHeading("Historical data", "Explore recorded environmental readings and trends over time."), 0, 0);

            // Filters
            CardPanel filters = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(0), Margin = new Padding(0, 0, 0, S(20)) };
            roomSelect.SetItems(State.Rooms.Select(r => r.RoomID));
            sensorSelect.SetItems(State.Rooms[0].Sensors.Select(s => SensorNames.For(s)));
            roomSelect.AccessibleName = "Room";
            sensorSelect.AccessibleName = "Sensor";
            roomSelect.Size = new Size(S(220), S(34));
            sensorSelect.Size = new Size(S(220), S(34));
            rangeSelect.Size = new Size(S(240), S(34));
            rangeSelect.SelectedIndex = 1;
            rangeSelect.AccessibleName = "Time range";
            FlatButton apply = new FlatButton("Apply filters", ButtonKind.Primary) { Size = new Size(S(200), S(36)) };
            apply.Click += (_, _) => ApplyFilters();
            filters.Controls.AddRange(new Control[] { roomSelect, sensorSelect, rangeSelect, apply });
            filters.Layout += (_, _) =>
            {
                int y = (filters.Height - S(34)) / 2;
                roomSelect.Location = new Point(S(20), y);
                sensorSelect.Location = new Point(roomSelect.Right + S(16), y);
                rangeSelect.Location = new Point(sensorSelect.Right + S(16), y);
                apply.Location = new Point(filters.Width - S(20) - apply.Width, (filters.Height - apply.Height) / 2);
            };
            layout.Controls.Add(filters, 0, 1);

            // Summary values
            TableLayoutPanel stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, S(20)) };
            StatTile[] tiles = { latestTile, minimumTile, maximumTile, averageTile };
            for (int i = 0; i < tiles.Length; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
                tiles[i].Margin = new Padding(i == 0 ? 0 : S(10), 0, i == 3 ? 0 : S(10), 0);
                stats.Controls.Add(tiles[i], i, 0);
            }
            layout.Controls.Add(stats, 0, 2);

            // Chart
            CardPanel chartCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(S(20), S(16), S(20), S(12)), Margin = new Padding(0, 0, 0, S(20)), MinimumSize = new Size(0, S(260)) };
            Panel chartHeader = new Panel { Dock = DockStyle.Top, Height = S(48), BackColor = Theme.Surface };
            chartTitle = Ui.Label("", Theme.Px(15, FontStyle.Bold), Theme.Text);
            chartSubtitle = Ui.Label("", Theme.Px(13), Theme.MutedText);
            ChartLegend legend = new ChartLegend { BackColor = Theme.Surface, Size = new Size(S(420), S(20)), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            chartHeader.Controls.AddRange(new Control[] { chartTitle, chartSubtitle, legend });
            chartHeader.Layout += (_, _) =>
            {
                chartTitle.Location = new Point(0, 0);
                chartSubtitle.Location = new Point(0, S(24));
                legend.Location = new Point(chartHeader.Width - legend.Width, S(2));
            };
            chart.Dock = DockStyle.Fill;
            chartCard.Controls.Add(chart);
            chartCard.Controls.Add(chartHeader);
            layout.Controls.Add(chartCard, 0, 3);

            // Recent readings
            CardPanel recentCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(S(4), S(14), S(4), S(8)), Margin = new Padding(0), MinimumSize = new Size(0, S(200)) };
            Label recentTitle = Ui.Label("Recent readings", Theme.Px(15, FontStyle.Bold), Theme.Text);
            recentTitle.Dock = DockStyle.Top;
            recentTitle.Padding = new Padding(S(16), 0, 0, S(6));
            recent.Dock = DockStyle.Fill;
            recent.HeaderBackground = false;
            recent.RowHeightPx = 34;
            recent.EmptyText = "No readings in this range yet.";
            recent.SetColumns(
                new TableColumn("Timestamp", 1.2f),
                new TableColumn("Room", 1f),
                new TableColumn("Sensor", 1.2f),
                new TableColumn("Value", 1f),
                new TableColumn("Status", 1f));
            recentCard.Controls.Add(recent);
            recentCard.Controls.Add(recentTitle);
            layout.Controls.Add(recentCard, 0, 4);

            Controls.Add(layout);
        }


        public override void OnShown()
        {
            // Use the dashboard's selected room only on the first visit.
            // Keep the Historical Data filters when returning to this page.
            if (!hasOpenedBefore)
            {
                roomSelect.SelectedIndex = State.RoomIndex;
                hasOpenedBefore = true;
            }

            ApplyFilters();
        }


        public override void OnDataUpdated() => ShowData();

        private void ApplyFilters()
        {
            appliedRoom = Math.Max(roomSelect.SelectedIndex, 0);
            appliedSensor = Math.Max(sensorSelect.SelectedIndex, 0);
            appliedRange = rangeSelect.SelectedIndex;
            ShowData();
        }

        // Reads the chosen sensor's saved readings from SQLite and updates the page
        private void ShowData()
        {
            Room room = State.Rooms[appliedRoom];
            Sensor sensor = room.Sensors[appliedSensor];
            string unit = SensorTile.DisplayUnit(sensor.Unit);
            string name = SensorNames.For(sensor);
            DateTime to = DateTime.Now;
            DateTime from = to - Ranges[appliedRange].Span;

            // A database read error keeps the last graph on screen with a short note, instead of
            // replacing it with an empty graph; the next refresh tries again
            List<ReadingRecord> readings;
            try
            {
                readings = State.Database.GetReadings(room.RoomID, sensor.DeviceID, from);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is IOException || ex is FormatException)
            {
                chart.ShowProblem("Couldn't refresh readings. Retrying…");
                return;
            }
            if (readings.Count == 0 && State.Database.LastError?.StartsWith("Could not read") == true)
            {
                chart.ShowProblem("Couldn't refresh readings. Retrying…");
                return;
            }

            (double minValid, double maxValid) = TrendSeries.PlausibleRange(sensor.Unit);

            chartTitle.Text = $"{name} over time";
            chartSubtitle.Text = $"{room.RoomID} · {Ranges[appliedRange].Short} · Warning from {sensor.WarningLimit:0.##} {unit} · Critical from {sensor.CriticalLimit:0.##} {unit} · Simulated readings";
            chart.SetData(readings, Bands(sensor), from, to, minValid, maxValid);

            // Summary values use real readings only (never estimated values)
            List<TrendPoint> valid = TrendSeries.Clean(readings, minValid, maxValid);
            if (valid.Count == 0)
            {
                foreach (StatTile tile in new[] { latestTile, minimumTile, maximumTile, averageTile })
                    tile.SetText("--", Theme.MutedText);
            }
            else
            {
                latestTile.SetText($"{valid[^1].Value:0.#} {unit}", Theme.Text);
                minimumTile.SetText($"{valid.Min(r => r.Value):0.#} {unit}", Theme.Text);
                maximumTile.SetText($"{valid.Max(r => r.Value):0.#} {unit}", Theme.Text);
                averageTile.SetText($"{valid.Average(r => r.Value):0.#} {unit}", Theme.Text);
            }

            // Ten newest readings
            recent.SetRows(readings.AsEnumerable().Reverse().Take(10).Select(r => new TableRow(
                r.Timestamp.ToString("HH:mm:ss"),
                room.RoomID,
                name,
                r.Value.HasValue ? $"{r.Value:0.##} {unit}" : "No data",
                new TableCell(r.Status, Theme.ForStatus(r.Status), bold: r.Status != "Normal"))
            { Key = r.Timestamp }).ToList());
        }

        // Warning and critical bands from the sensor's configured limits
        private static List<ChartBand> Bands(Sensor sensor)
        {
            List<ChartBand> bands = new List<ChartBand>
            {
                new ChartBand(sensor.WarningLimit, sensor.CriticalLimit, Theme.Warning),
                new ChartBand(sensor.CriticalLimit, double.PositiveInfinity, Theme.Critical)
            };

            // Power also has low-voltage limits (PowerSensor: warning below 210 V, critical below 200 V)
            if (sensor is PowerSensor)
            {
                bands.Add(new ChartBand(200, 210, Theme.Warning));
                bands.Add(new ChartBand(double.NegativeInfinity, 200, Theme.Critical));
            }
            return bands;
        }
    }
}
