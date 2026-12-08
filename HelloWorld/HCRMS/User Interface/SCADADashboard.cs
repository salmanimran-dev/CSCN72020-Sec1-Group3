
using System.Media;
using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // P17 - Main SCADA dashboard (IR-01), laid out as in the project pitch
    public partial class SCADADashboard : Form
    {
        // Sidebar colours for the selected and unselected pages
        private static readonly Color NavSelected = Color.FromArgb(31, 111, 178);
        private static readonly Color NavNormal = Color.FromArgb(18, 38, 63);

        // Saves readings, alarms and events to SQLite
        private readonly DatabaseManager database;

        // Reads new values for every room and raises alerts
        private readonly ScadaMonitor monitor;

        //Control HVAC, ventilation, humidifier and dehumidifier
        private readonly ControllerManager controllers;

        // One tile for each sensor in the selected room
        private readonly List<SensorTile> tiles = new List<SensorTile>();

        // Fonts for the Status column on the Alarm History page
        private Font? acknowledgedFont;
        private Font? acknowledgeLinkFont;

        // Remembers what the alarm history last showed
        private string lastAlarmsKey = "";

        // Event Log and Command Log pages
        private Button btnNavEventLog = null!;
        private Button btnNavCommandLog = null!;

        private DataGridView dgvEvents = null!;
        private DataGridView dgvCommands = null!;

        public SCADADashboard()
        {
            InitializeComponent();

            // Create the Event Log and Command Log navigation and pages
            InitializeLogNavigation();
            InitializeLogPages();

            // Create the ICU, NICU and operating room with their seven sensors
            List<Room> rooms = RoomFactory.CreateDefaultRooms();

            // Use CSV files from the SimulatedData folder if there are any,
            // otherwise use the built-in simulator
            string dataFolder = Path.Combine(AppContext.BaseDirectory, "SimulatedData");
            IReadingSource source = ReadingSources.Create(dataFolder, rooms);

            database = new DatabaseManager(DatabaseManager.DefaultDatabasePath());
            monitor = new ScadaMonitor(rooms, source, database);
            monitor.AlertRaised += Monitor_AlertRaised;
            controllers = monitor.Controllers;

            foreach (Room room in monitor.Rooms)
            {
                cboRoom.Items.Add($"{room.RoomID}  ({room.RoomType})");
            }

            // Save the rooms and sensors, then read the first values
            monitor.Start();
            monitor.Poll();

            // Selecting the first room draws the tiles
            cboRoom.SelectedIndex = 0;

            tmrPoll.Start();
        }

        // Returns the room picked in the room selector
        private Room SelectedRoom
        {
            get { return monitor.Rooms[Math.Max(cboRoom.SelectedIndex, 0)]; }
        }

        // =====================================
        // Event Log and Command Log pages
        // =====================================

        // Adds Event Log and Command Log buttons to the sidebar.
        private void InitializeLogNavigation()
        {
            btnNavEventLog = new Button
            {
                BackColor = NavNormal,
                FlatStyle = btnNavSettings.FlatStyle,
                Font = btnNavSettings.Font,
                ForeColor = btnNavSettings.ForeColor,
                Margin = btnNavSettings.Margin,
                Padding = btnNavSettings.Padding,
                Size = btnNavSettings.Size,
                Text = "Event Log",
                TextAlign = btnNavSettings.TextAlign,
                UseVisualStyleBackColor = false
            };

            btnNavEventLog.FlatAppearance.BorderSize = 0;
            btnNavEventLog.Click += btnNavEventLog_Click;

            btnNavCommandLog = new Button
            {
                BackColor = NavNormal,
                FlatStyle = btnNavSettings.FlatStyle,
                Font = btnNavSettings.Font,
                ForeColor = btnNavSettings.ForeColor,
                Margin = btnNavSettings.Margin,
                Padding = btnNavSettings.Padding,
                Size = btnNavSettings.Size,
                Text = "Command Log",
                TextAlign = btnNavSettings.TextAlign,
                UseVisualStyleBackColor = false
            };

            btnNavCommandLog.FlatAppearance.BorderSize = 0;
            btnNavCommandLog.Click += btnNavCommandLog_Click;

            flpNav.Controls.Add(btnNavEventLog);
            flpNav.Controls.Add(btnNavCommandLog);
        }


        // Creates the Event Log and Command Log tables.
        private void InitializeLogPages()
        {
            dgvEvents = new DataGridView
            {
                Name = "dgvEvents",
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                RowTemplate = { Height = 34 },
                DefaultCellStyle =
        {
            WrapMode = DataGridViewTriState.True
        },
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                Visible = false
            };

            dgvCommands = new DataGridView
            {
                Name = "dgvCommands",
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                RowTemplate = { Height = 34 },
                DefaultCellStyle =
        {
            WrapMode = DataGridViewTriState.True
        },
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                Visible = false
            };

            // Double-click a row to expand or collapse its description.
            dgvEvents.CellDoubleClick += LogGrid_CellDoubleClick;
            dgvCommands.CellDoubleClick += LogGrid_CellDoubleClick;

            pnlPages.Controls.Add(dgvEvents);
            pnlPages.Controls.Add(dgvCommands);
        }


        // Opens the Event Log page
        private void btnNavEventLog_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavEventLog);
        }

        // Opens the Command Log page
        private void btnNavCommandLog_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavCommandLog);
        }


        // Expands or collapses a log row when the user double-clicks it.
        private void LogGrid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (sender is not DataGridView grid || e.RowIndex < 0)
                return;

            DataGridViewRow row = grid.Rows[e.RowIndex];

            // Expanded rows return to normal height.
            if (row.Height > 40)
            {
                row.Height = 34;
            }
            else
            {
                // Expand the row so the complete description is easier to read.
                row.Height = 160;
            }
        }


        // Loads the saved events into the Event Log table
        private void RefreshEventLog()
        {
            dgvEvents.DataSource = database.GetEvents(300);
        }

        // Loads the saved commands into the Command Log table
        private void RefreshCommandLog()
        {
            dgvCommands.DataSource = database.GetCommands(300);
        }

        // =====================================
        // Navigation events
        // =====================================

        private void btnNavDashboard_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavDashboard);
        }

        private void btnNavAlarmHistory_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavAlarmHistory);
        }

        private void btnNavControls_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavControls);
            BuildControlsPage();
        }

        private void btnNavHistoricalData_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavHistoricalData);
        }

        private void btnNavSettings_Click(object? sender, EventArgs e)
        {
            ShowPage(btnNavSettings);
        }

        // =====================================
        // Other events
        // =====================================

        private void btnAcknowledge_Click(object? sender, EventArgs e)
        {
            List<SensorAlert> alerts = new List<SensorAlert>();

            foreach (ListViewItem item in lvAlerts.SelectedItems)
            {
                if (item.Tag is SensorAlert alert)
                    alerts.Add(alert);
            }

            if (alerts.Count == 0)
            {
                MessageBox.Show(
                    "Select one or more alerts in the list first, then click \"Acknowledge selected\".",
                    "No alert selected");
                return;
            }

            // The acknowledgement and its time are logged (FR-07)
            foreach (SensorAlert alert in alerts)
            {
                monitor.Acknowledge(alert);
            }

            RefreshDashboard(true);
        }

        // Plays a sound for critical alerts (UR-02)
        private void Monitor_AlertRaised(object? sender, SensorAlert alert)
        {
            if (alert.Level == "Critical")
                SystemSounds.Hand.Play();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            tmrPoll.Stop();
            monitor.Stop();
            base.OnFormClosing(e);
        }

        // =====================================
        // Dashboard updates and navigation
        // =====================================

        // Shows the page for the clicked sidebar button
        // and highlights that button
        private void ShowPage(Button navButton)
        {
            tlpDashboard.Visible = navButton == btnNavDashboard;
            dgvAlarms.Visible = navButton == btnNavAlarmHistory;
            lblControlsPage.Visible = navButton == btnNavControls;
            lblHistoricalDataPage.Visible = navButton == btnNavHistoricalData;
            pnlSettings.Visible = navButton == btnNavSettings;

            dgvEvents.Visible = navButton == btnNavEventLog;
            dgvCommands.Visible = navButton == btnNavCommandLog;

            Button[] navButtons =
            {
                btnNavDashboard,
                btnNavControls,
                btnNavAlarmHistory,
                btnNavHistoricalData,
                btnNavSettings,
                btnNavEventLog,
                btnNavCommandLog
            };

            foreach (Button button in navButtons)
            {
                button.BackColor = button == navButton ? NavSelected : NavNormal;
            }

            RefreshAlarmHistory(true);

            if (dgvEvents.Visible)
                RefreshEventLog();

            if (dgvCommands.Visible)
                RefreshCommandLog();

            if (pnlSettings.Visible)
                ShowThresholds();
        }

        // Reads new values every 2 seconds (NFR-01)
        private void tmrPoll_Tick(object? sender, EventArgs e)
        {
            tmrPoll.Stop();

            try
            {
                monitor.Poll();
                RefreshDashboard(false);
            }
            catch (Exception ex)
            {
                lblDatabase.Text = $"Update failed: {ex.Message}. Monitoring will try again in 2 seconds.";
            }
            finally
            {
                tmrPoll.Start();
            }
        }

        private void cboRoom_SelectedIndexChanged(object? sender, EventArgs e)
        {
            Room room = SelectedRoom;
            lblRoomName.Text = room.RoomID;

            BuildSensorTiles(room);
            RefreshDashboard(true);

            if (pnlSettings.Visible)
                ShowThresholds();
            // Refresh equipment controls when the selected room changes.
            if (lblControlsPage.Visible)
                BuildControlsPage();
        }




        // =====================================
        // Alarm History page
        // =====================================

        // Hides the raw true/false column; the Status column shows it instead
        private void dgvAlarms_DataBindingComplete(
            object? sender,
            DataGridViewBindingCompleteEventArgs e)
        {
            if (dgvAlarms.Columns.Contains("Acknowledged"))
                dgvAlarms.Columns["Acknowledged"]!.Visible = false;

            colAckStatus.DisplayIndex = dgvAlarms.Columns.Count - 1;
        }

        // Shows a green tick for acknowledged alarms,
        // or a link-style "Acknowledge" for the rest
        private void dgvAlarms_CellFormatting(
            object? sender,
            DataGridViewCellFormattingEventArgs e)
        {
            if (e.ColumnIndex != colAckStatus.Index || e.RowIndex < 0)
                return;

            if (dgvAlarms.Rows[e.RowIndex].DataBoundItem is not AlarmRecord alarm)
                return;

            if (alarm.Acknowledged)
            {
                e.Value = "✓ Acknowledged";
                e.CellStyle!.ForeColor = Color.FromArgb(46, 125, 50);
                acknowledgedFont ??= new Font(dgvAlarms.Font, FontStyle.Bold);
                e.CellStyle.Font = acknowledgedFont;
            }
            else
            {
                e.Value = "Acknowledge";
                e.CellStyle!.ForeColor = Color.FromArgb(31, 111, 178);
                acknowledgeLinkFont ??= new Font(dgvAlarms.Font, FontStyle.Underline);
                e.CellStyle.Font = acknowledgeLinkFont;
            }

            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            e.FormattingApplied = true;
        }

        // Clicking "Acknowledge" acknowledges that alarm,
        // even one from an earlier run (FR-07)
        private void dgvAlarms_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.ColumnIndex != colAckStatus.Index || e.RowIndex < 0)
                return;

            if (dgvAlarms.Rows[e.RowIndex].DataBoundItem is not AlarmRecord alarm ||
                alarm.Acknowledged)
                return;

            monitor.Acknowledge(alarm);
            RefreshDashboard(true);
        }


        // =====================================
        // Controls page
        // =====================================

        // Builds the equipment controls for the selected room.
        private void BuildControlsPage()
        {
            Room room = SelectedRoom;

            lblControlsPage.SuspendLayout();
            lblControlsPage.Controls.Clear();

            TableLayoutPanel page = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.White
            };

            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Label title = new Label
            {
                Text = $"Equipment Controls - {room.RoomID}",
                AutoSize = true,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                ForeColor = Color.FromArgb(18, 38, 63),
                Margin = new Padding(0, 0, 0, 6)
            };

            Label description = new Label
            {
                Text = "Monitor and manage the environmental equipment in this room.",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = Color.FromArgb(100, 110, 120),
                Margin = new Padding(0, 0, 0, 18)
            };

            FlowLayoutPanel cards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.White,
                Padding = new Padding(0, 4, 8, 8)
            };

            // HVAC controls
            NumericUpDown temperatureInput = new NumericUpDown
            {
                Minimum = 16,
                Maximum = 30,
                DecimalPlaces = 1,
                Increment = 0.5M,
                Value = (decimal)room.HVAC.TemperatureSetpoint,
                Width = 95,
                Font = new Font("Segoe UI", 10F)
            };

            Button applyTemperature = CreateControlButton("Apply");

            applyTemperature.Click += (sender, e) =>
            {
                try
                {
                    controllers.SetTemperature(
                        room,
                        (double)temperatureInput.Value);

                    MessageBox.Show(
                        "Temperature setpoint updated successfully.",
                        "HVAC",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        ex.Message,
                        "Unable to update temperature",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            };

            FlowLayoutPanel temperatureRow = CreateControlRow(
                "Temperature (°C)",
                temperatureInput,
                applyTemperature);

            cards.Controls.Add(CreateEquipmentCard(
                "HVAC System",
                "Controls the room heating and cooling system.",
                room.HVAC.IsOn,
                () =>
                {
                    controllers.SetHVAC(room, !room.HVAC.IsOn);
                    BuildControlsPage();
                },
                temperatureRow));

            // Ventilation controls
            NumericUpDown fanSpeedInput = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 100,
                Increment = 5,
                Value = room.Ventilation.FanSpeed,
                Width = 95,
                Font = new Font("Segoe UI", 10F)
            };

            Button applyFanSpeed = CreateControlButton("Apply");

            applyFanSpeed.Click += (sender, e) =>
            {
                try
                {
                    controllers.SetFanSpeed(
                        room,
                        (int)fanSpeedInput.Value);

                    MessageBox.Show(
                        "Fan speed updated successfully.",
                        "Ventilation",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        ex.Message,
                        "Unable to update fan speed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            };

            FlowLayoutPanel fanSpeedRow = CreateControlRow(
                "Fan speed (%)",
                fanSpeedInput,
                applyFanSpeed);

            cards.Controls.Add(CreateEquipmentCard(
                "Ventilation System",
                "Controls room air circulation and ventilation.",
                room.Ventilation.IsOn,
                () =>
                {
                    controllers.SetVentilation(room, !room.Ventilation.IsOn);
                    BuildControlsPage();
                },
                fanSpeedRow));

            // Humidifier controls
            cards.Controls.Add(CreateEquipmentCard(
                "Humidifier",
                "Adds moisture to maintain room humidity.",
                room.Humidifier.IsOn,
                () =>
                {
                    controllers.SetHumidifier(room, !room.Humidifier.IsOn);
                    BuildControlsPage();
                }));

            // Dehumidifier controls
            cards.Controls.Add(CreateEquipmentCard(
                "Dehumidifier",
                "Removes excess moisture from the room.",
                room.Dehumidifier.IsOn,
                () =>
                {
                    controllers.SetDehumidifier(room, !room.Dehumidifier.IsOn);
                    BuildControlsPage();
                }));
            // P32 - Simulated medical equipment controls
            foreach (MedicalEquipment equipment in room.MedicalDevices)
            {
                cards.Controls.Add(CreateEquipmentCard(
                    equipment.EquipmentName,
                    $"Simulated medical device - {equipment.DeviceID}",
                    equipment.IsOn,
                    () =>
                    {
                        if (equipment.IsOn)
                        {
                            equipment.TurnOff();
                        }
                        else
                        {
                            equipment.TurnOn();
                        }

                        BuildControlsPage();
                    }));
            }
            page.Controls.Add(title, 0, 0);
            page.Controls.Add(description, 0, 1);
            page.Controls.Add(cards, 0, 2);

            lblControlsPage.Controls.Add(page);
            lblControlsPage.ResumeLayout(true);
        }

        // Creates a standard equipment card.
        private Panel CreateEquipmentCard(
            string equipmentName,
            string description,
            bool isOn,
            Action toggleAction,
            params Control[] extraControls)
        {
            Panel card = new Panel
            {
                Width = 470,
                Height = 220,
                BackColor = Color.FromArgb(250, 252, 254),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(16),
                Margin = new Padding(0, 0, 18, 18)
            };

            Label title = new Label
            {
                Text = equipmentName,
                AutoSize = true,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(18, 38, 63),
                Location = new Point(16, 14)
            };

            Label details = new Label
            {
                Text = description,
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(100, 110, 120),
                Location = new Point(16, 43)
            };

            Label status = new Label
            {
                Text = isOn ? "● ON" : "● OFF",
                AutoSize = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = isOn
                    ? Color.FromArgb(46, 125, 50)
                    : Color.FromArgb(117, 117, 117),
                Location = new Point(16, 78)
            };

            Button toggleButton = CreateControlButton(
                isOn ? "Turn Off" : "Turn On");

            toggleButton.Location = new Point(16, 108);
            toggleButton.Click += (sender, e) => toggleAction();

            card.Controls.Add(title);
            card.Controls.Add(details);
            card.Controls.Add(status);
            card.Controls.Add(toggleButton);

            int nextY = 153;

            foreach (Control control in extraControls)
            {
                control.Location = new Point(16, nextY);
                card.Controls.Add(control);
                nextY += control.Height + 8;
            }

            return card;
        }

        // Creates a row containing a setting, its input and an Apply button.
        private FlowLayoutPanel CreateControlRow(
            string labelText,
            Control input,
            Button applyButton)
        {
            FlowLayoutPanel row = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            Label label = new Label
            {
                Text = labelText,
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(18, 38, 63),
                Margin = new Padding(0, 7, 10, 0)
            };

            applyButton.Margin = new Padding(10, 0, 0, 0);

            row.Controls.Add(label);
            row.Controls.Add(input);
            row.Controls.Add(applyButton);

            return row;
        }

        // Creates a consistent blue action button.
        private Button CreateControlButton(string buttonText)
        {
            Button button = new Button
            {
                Text = buttonText,
                AutoSize = true,
                BackColor = Color.FromArgb(31, 111, 178),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Padding = new Padding(12, 4, 12, 4),
                Cursor = Cursors.Hand
            };

            button.FlatAppearance.BorderSize = 0;

            return button;
        }


        // =====================================
        // Settings page
        // =====================================

        // Lists the selected room's sensors with their current limits
        private void ShowThresholds()
        {
            Room room = SelectedRoom;
            lblSettingsTitle.Text = $"Alarm thresholds – {room.RoomID}";

            dgvThresholds.Rows.Clear();

            foreach (Sensor sensor in room.Sensors)
            {
                int row = dgvThresholds.Rows.Add(
                    SensorNames.For(sensor),
                    sensor.Unit,
                    sensor.WarningLimit.ToString("0.##"),
                    sensor.CriticalLimit.ToString("0.##"));

                dgvThresholds.Rows[row].Tag = sensor;
            }

            lblSettingsMessage.Text = "";
        }

        // Checks every row first and saves nothing if any limit is invalid (FR-09)
        private void btnSaveThresholds_Click(object? sender, EventArgs e)
        {
            dgvThresholds.EndEdit();

            Room room = SelectedRoom;

            List<(Sensor Sensor, double Warning, double Critical)> changes =
                new List<(Sensor, double, double)>();

            foreach (DataGridViewRow row in dgvThresholds.Rows)
            {
                if (row.Tag is not Sensor sensor)
                    continue;

                string name = SensorNames.For(sensor);

                if (!double.TryParse(
                        Convert.ToString(row.Cells[colThrWarning.Index].Value),
                        out double warning) ||
                    !double.TryParse(
                        Convert.ToString(row.Cells[colThrCritical.Index].Value),
                        out double critical))
                {
                    ShowSettingsMessage(
                        $"Not saved. {name}: enter the limits as numbers.",
                        false);
                    return;
                }

                string? error = ScadaMonitor.ValidateThreshold(
                    sensor, warning, critical);

                if (error != null)
                {
                    ShowSettingsMessage($"Not saved. {error}", false);
                    return;
                }

                changes.Add((sensor, warning, critical));
            }

            foreach (var change in changes)
            {
                if (change.Sensor.WarningLimit != change.Warning ||
                    change.Sensor.CriticalLimit != change.Critical)
                {
                    monitor.SetThreshold(
                        room,
                        change.Sensor,
                        change.Warning,
                        change.Critical);
                }
            }

            ShowSettingsMessage(
                $"Saved. New readings in {room.RoomID} now use these limits.",
                true);
        }

        private void ShowSettingsMessage(string text, bool success)
        {
            lblSettingsMessage.ForeColor =
                success ? Color.FromArgb(46, 125, 50) : Color.DarkRed;

            lblSettingsMessage.Text = text;
        }

        // =====================================
        // Dashboard display
        // =====================================

        // Creates one tile for each sensor in the room
        private void BuildSensorTiles(Room room)
        {
            tlpSensors.SuspendLayout();
            tlpSensors.Controls.Clear();

            foreach (SensorTile oldTile in tiles)
            {
                oldTile.Dispose();
            }

            tiles.Clear();

            foreach (Sensor sensor in room.Sensors)
            {
                SensorTile tile = new SensorTile();
                tiles.Add(tile);
                tlpSensors.Controls.Add(tile);
            }

            tlpSensors.ResumeLayout(true);
        }

        private void RefreshDashboard(bool forceHistory)
        {
            Room room = SelectedRoom;

            for (int i = 0; i < tiles.Count && i < room.Sensors.Count; i++)
            {
                tiles[i].ShowSensor(room.Sensors[i]);
            }

            UpdateAlertList();
            UpdateCriticalBanner();
            RefreshAlarmHistory(forceHistory);
            UpdateStatusBar();
        }

        // Lists all unacknowledged alerts:
        // Critical first, then Failed, then Warning
        private void UpdateAlertList()
        {
            // Keep the user's selection when the list is rebuilt
            HashSet<SensorAlert> selected = new HashSet<SensorAlert>();

            foreach (ListViewItem item in lvAlerts.SelectedItems)
            {
                if (item.Tag is SensorAlert alert)
                    selected.Add(alert);
            }

            List<SensorAlert> ordered = monitor.ActiveAlerts
                .OrderBy(a => StatusStyle.For(a.Level).Rank)
                .ThenByDescending(a => a.Timestamp)
                .ToList();

            lvAlerts.BeginUpdate();
            lvAlerts.Items.Clear();

            foreach (SensorAlert alert in ordered)
            {
                ListViewItem item = new ListViewItem(new[]
                {
                    alert.Timestamp.ToString("HH:mm:ss"),
                    alert.RoomID,
                    alert.SensorName,
                    alert.ValueText,
                    StatusStyle.For(alert.Level).Label
                });

                item.Tag = alert;
                lvAlerts.Items.Add(item);
                item.Selected = selected.Contains(alert);
            }

            lvAlerts.EndUpdate();

            btnAcknowledge.Enabled = ordered.Count > 0;
        }

        // Shows critical alerts in red at the top of the screen (UR-02)
        private void UpdateCriticalBanner()
        {
            SensorAlert? newest = monitor.ActiveAlerts
                .Where(a => a.Level == "Critical")
                .OrderByDescending(a => a.Timestamp)
                .FirstOrDefault();

            if (newest == null)
            {
                lblCriticalBanner.Visible = false;
                return;
            }

            // The room's alarm (P15) sounds until its critical alerts are acknowledged
            string alarm = monitor.Alarms
                .GetAlarmController(newest.RoomID)
                .IsOn ? "   ·   Room alarm sounding" : "";

            lblCriticalBanner.Text =
                $"CRITICAL:  {newest.RoomID} – {newest.SensorName} {newest.ValueText} at {newest.Timestamp:HH:mm:ss}{alarm}";

            lblCriticalBanner.Visible = true;
        }

        // Shows the saved alarms for the selected room (read-only, NFR-05)
        private void RefreshAlarmHistory(bool force)
        {
            if (!dgvAlarms.Visible)
                return;

            string roomId = SelectedRoom.RoomID;
            List<AlarmRecord> alarms = database.GetAlarms(roomId, 300);

            int acknowledged = alarms.Count(a => a.Acknowledged);

            string key =
                $"{roomId}|{alarms.FirstOrDefault()?.AlarmID}|{alarms.Count}|{acknowledged}";

            if (force || key != lastAlarmsKey)
            {
                dgvAlarms.DataSource = alarms;
                lastAlarmsKey = key;
            }
        }

        // Shows whether the database is working, in plain language (UR-05)
        private void UpdateStatusBar()
        {
            if (database.PendingWriteCount > 0)
            {
                lblDatabase.ForeColor = Color.DarkRed;
                lblDatabase.Text =
                    $"Database unavailable – {database.PendingWriteCount} record(s) are kept in memory " +
                    "and will be saved automatically when it is available again.";
            }
            else if (database.LastError != null)
            {
                lblDatabase.ForeColor = Color.DarkRed;
                lblDatabase.Text = $"Database problem: {database.LastError}";
            }
            else
            {
                lblDatabase.ForeColor = SystemColors.ControlText;
                lblDatabase.Text = $"Saving to {database.DatabasePath}";
            }
        }
    }
}
