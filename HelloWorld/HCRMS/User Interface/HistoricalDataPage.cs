using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // One summary card: a caption, a large value and either a detail line or a status badge
    internal class StatCard : CardPanel
    {
        private readonly Label lblValue;
        private readonly Label lblDetail;
        private readonly StatusBadge badge;

        public StatCard(string caption)
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 12, 0);

            FlowLayoutPanel stack = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Surface
            };

            Label lblCaption = new Label
            {
                AutoSize = true,
                Text = caption.ToUpperInvariant(),
                Font = new Font(Theme.FontName, 8.25F, FontStyle.Bold),
                ForeColor = Theme.MutedText,
                BackColor = Theme.Surface,
                Margin = new Padding(0)
            };

            lblValue = new Label
            {
                AutoSize = true,
                Text = "–",
                Font = new Font(Theme.FontName, 20F, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 2, 0, 0)
            };

            lblDetail = new Label
            {
                AutoSize = true,
                Font = new Font(Theme.FontName, 9F),
                ForeColor = Theme.MutedText,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 4, 0, 0)
            };

            badge = new StatusBadge { Visible = false };

            stack.Controls.Add(lblCaption);
            stack.Controls.Add(lblValue);
            stack.Controls.Add(lblDetail);
            stack.Controls.Add(badge);
            Controls.Add(stack);
        }

        public void SetValue(string value, string detail)
        {
            lblValue.Text = value;
            lblDetail.Text = detail;
            lblDetail.Visible = true;
            badge.Visible = false;
        }

        public void SetStatus(string value, string status)
        {
            lblValue.Text = value;
            badge.Status = status;
            badge.Visible = true;
            lblDetail.Visible = false;
        }
    }

    // P19 - Historical Data page (FR-06): pick a sensor and time range for the selected room,
    // then see summary cards and a trend graph of the readings saved in SQLite
    internal class HistoricalDataPage : UserControl
    {
        // Time ranges offered on the page
        private static readonly (string Name, TimeSpan Span)[] Ranges =
        {
            ("Last 5 minutes", TimeSpan.FromMinutes(5)),
            ("Last hour", TimeSpan.FromHours(1)),
            ("Last 24 hours", TimeSpan.FromHours(24))
        };

        private readonly DatabaseManager database;
        private readonly IReadOnlyList<Room> rooms;

        private readonly List<PillButton> sensorPills = new List<PillButton>();
        private readonly List<PillButton> rangePills = new List<PillButton>();

        private readonly StatCard cardCurrent = new StatCard("Current");
        private readonly StatCard cardLowest = new StatCard("Lowest");
        private readonly StatCard cardAverage = new StatCard("Average");
        private readonly StatCard cardHighest = new StatCard("Highest");

        private readonly Label lblChartTitle;
        private readonly Label lblChartSubtitle;
        private readonly TrendChart chart;

        private int roomIndex;
        private int sensorIndex;
        private int rangeIndex;

        public HistoricalDataPage(DatabaseManager database, IReadOnlyList<Room> rooms)
        {
            this.database = database;
            this.rooms = rooms;

            BackColor = Theme.Canvas;
            Font = new Font(Theme.FontName, 10F);
            DoubleBuffered = true;

            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Theme.Canvas,
                Padding = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildFilters(), 0, 1);
            root.Controls.Add(BuildStats(), 0, 2);

            // Chart card: title and subtitle above the trend graph
            CardPanel chartCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 16, 0, 0) };
            TableLayoutPanel chartLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Theme.Surface
            };
            chartLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            chartLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            FlowLayoutPanel chartHeader = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 0, 0, 8)
            };
            lblChartTitle = new Label
            {
                AutoSize = true,
                Font = new Font(Theme.FontName, 13F, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Theme.Surface,
                Margin = new Padding(0)
            };
            lblChartSubtitle = new Label
            {
                AutoSize = true,
                Font = new Font(Theme.FontName, 9F),
                ForeColor = Theme.MutedText,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 2, 0, 0)
            };
            chartHeader.Controls.Add(lblChartTitle);
            chartHeader.Controls.Add(lblChartSubtitle);

            chart = new TrendChart { Dock = DockStyle.Fill, Margin = new Padding(0) };

            chartLayout.Controls.Add(chartHeader, 0, 0);
            chartLayout.Controls.Add(chart, 0, 1);
            chartCard.Controls.Add(chartLayout);
            root.Controls.Add(chartCard, 0, 3);

            Controls.Add(root);
            SelectPill(sensorPills, 0);
            SelectPill(rangePills, 0);
        }

        // Page title and a short description
        private Control BuildHeader()
        {
            FlowLayoutPanel header = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Canvas,
                Margin = new Padding(0, 0, 0, 16)
            };

            header.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "Historical Data",
                Font = new Font(Theme.FontName, 20F, FontStyle.Bold),
                ForeColor = Theme.Text,
                Margin = new Padding(0)
            });
            header.Controls.Add(new Label
            {
                AutoSize = true,
                Text = "Trends of the sensor readings saved in the SQLite database",
                Font = new Font(Theme.FontName, 10F),
                ForeColor = Theme.MutedText,
                Margin = new Padding(2, 2, 0, 0)
            });
            return header;
        }

        // Sensor and time range choices as rows of pill buttons (the room is picked in the page header)
        private Control BuildFilters()
        {
            CardPanel card = new CardPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(16, 16, 16, 8)
            };

            TableLayoutPanel grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Theme.Surface
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            AddPillRow(grid, 0, "Sensor", rooms[0].Sensors.Select(s => SensorNames.For(s)), sensorPills, index =>
            {
                sensorIndex = index;
                RefreshTrend();
            });

            AddPillRow(grid, 1, "Time range", Ranges.Select(r => r.Name), rangePills, index =>
            {
                rangeIndex = index;
                RefreshTrend();
            });

            card.Controls.Add(grid);
            return card;
        }

        private void AddPillRow(TableLayoutPanel grid, int row, string caption, IEnumerable<string> names,
                                List<PillButton> pills, Action<int> picked)
        {
            grid.Controls.Add(new Label
            {
                AutoSize = true,
                Text = caption.ToUpperInvariant(),
                Font = new Font(Theme.FontName, 8.25F, FontStyle.Bold),
                ForeColor = Theme.MutedText,
                BackColor = Theme.Surface,
                Margin = new Padding(0, 9, 16, 0)
            }, 0, row);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                WrapContents = false,
                BackColor = Theme.Surface,
                Margin = new Padding(0)
            };

            foreach (string name in names)
            {
                PillButton pill = new PillButton(name);
                int index = pills.Count;
                pill.Click += (_, _) =>
                {
                    SelectPill(pills, index);
                    picked(index);
                };
                pills.Add(pill);
                flow.Controls.Add(pill);
            }

            grid.Controls.Add(flow, 1, row);
        }

        // Current, lowest, average and highest value cards in one row
        private Control BuildStats()
        {
            TableLayoutPanel stats = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.Canvas,
                Margin = new Padding(0, 16, 0, 0)
            };

            StatCard[] cards = { cardCurrent, cardLowest, cardAverage, cardHighest };
            for (int i = 0; i < cards.Length; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
                if (i == cards.Length - 1)
                    cards[i].Margin = new Padding(0);
                stats.Controls.Add(cards[i], i, 0);
            }
            stats.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return stats;
        }

        private static void SelectPill(List<PillButton> pills, int index)
        {
            for (int i = 0; i < pills.Count; i++)
            {
                pills[i].Selected = i == index;
            }
        }

        // Called when the room changes in the dashboard's room selector
        public void ShowRoom(int index)
        {
            if (index < 0 || index >= rooms.Count)
                return;

            roomIndex = index;

            if (Visible)
                RefreshTrend();
        }

        // Reads the selected sensor's saved readings from SQLite and updates the cards and graph
        public void RefreshTrend()
        {
            Room room = rooms[roomIndex];
            Sensor sensor = room.Sensors[sensorIndex];
            string unit = sensor.Unit;
            DateTime to = DateTime.Now;
            DateTime from = to - Ranges[rangeIndex].Span;

            List<ReadingRecord> readings = database.GetReadings(room.RoomID, sensor.DeviceID, from);

            // Warning and critical limits as dashed lines; power also has low-voltage limits
            List<LimitLine> limits = new List<LimitLine>
            {
                new LimitLine(sensor.WarningLimit, Theme.Warning, "Warning", 0),
                new LimitLine(sensor.CriticalLimit, Theme.Critical, "Critical", 1)
            };
            if (sensor is PowerSensor)
            {
                limits.Add(new LimitLine(210, Theme.Warning, "Low warning", 0));
                limits.Add(new LimitLine(200, Theme.Critical, "Low critical", -1));
            }

            chart.SetData(readings, limits, from, to, unit);

            List<ReadingRecord> valid = readings.Where(r => r.Value.HasValue).ToList();
            int failed = readings.Count - valid.Count;

            lblChartTitle.Text = $"{SensorNames.For(sensor)} trend  ·  {room.RoomID}";
            lblChartSubtitle.Text = $"{Ranges[rangeIndex].Name}  ·  {readings.Count} readings saved every 2 seconds" +
                                    (failed > 0 ? $"  ·  {failed} failed" : "");

            // Current value comes from the live sensor, with its status badge
            string current = sensor.Status == "Failed" ? "No data" : $"{sensor.CurrentValue:0.##} {unit}";
            cardCurrent.SetStatus(current, sensor.Status);

            if (valid.Count == 0)
            {
                cardLowest.SetValue("–", "No readings yet");
                cardAverage.SetValue("–", "No readings yet");
                cardHighest.SetValue("–", "No readings yet");
                return;
            }

            ReadingRecord lowest = valid.MinBy(r => r.Value!.Value)!;
            ReadingRecord highest = valid.MaxBy(r => r.Value!.Value)!;
            double average = valid.Average(r => r.Value!.Value);

            cardLowest.SetValue($"{lowest.Value:0.##} {unit}", $"at {lowest.Timestamp:HH:mm:ss}");
            cardAverage.SetValue($"{average:0.##} {unit}", $"over {valid.Count} readings");
            cardHighest.SetValue($"{highest.Value:0.##} {unit}", $"at {highest.Timestamp:HH:mm:ss}");
        }
    }
}
