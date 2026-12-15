using HCRMS.Core;
using HCRMS.Models;

namespace HCRMS
{
    // One equipment card (Figma HVAC card, node 10:23: 556 x 228, 20 px padding).
    // Positions follow the handover geometry: the left column holds the reading, the right
    // column (anchored to the card's right edge) holds the setpoint, Apply and slider.
    internal sealed class EquipmentCard : CardPanel
    {
        public Label Title { get; }
        public Label PowerLabel { get; }
        public ToggleSwitch Power { get; } = new ToggleSwitch();
        public Label ReadingCaption { get; }
        public Label Reading { get; }
        public EquipmentIcon Icon { get; }

        // Setpoint controls (HVAC and ventilation only)
        public Label? SetpointCaption { get; private set; }
        public Label? AppliedNote { get; private set; }
        public NumberStepper? Stepper { get; private set; }
        public FlatButton? Apply { get; private set; }
        public RangeSlider? Slider { get; private set; }
        public Label? MinLabel { get; private set; }
        public Label? MaxLabel { get; private set; }

        // Staff know what each unit does, so cards show no descriptions or instructions:
        // only the name, the switch, the room reading and the controls
        public EquipmentCard(string title, string readingCaption, EquipmentKind kind)
        {
            Padding = new Padding(0);
            Margin = new Padding(0);
            Dock = DockStyle.Fill;

            Title = Ui.Label(title, Theme.Px(20, FontStyle.Bold), Theme.Text);
            PowerLabel = Ui.Label("OFF", Theme.Px(14, FontStyle.Bold), Theme.MutedText);
            ReadingCaption = Ui.Label(readingCaption, Theme.Px(15, FontStyle.Bold), Theme.Text);
            Reading = Ui.Label("--", Theme.Px(28, FontStyle.Bold), Theme.Text);
            Icon = new EquipmentIcon(kind);
            Power.AccessibleName = $"{title} power";

            Controls.AddRange(new Control[] { Title, PowerLabel, Power, ReadingCaption, Reading, Icon });
        }

        public void AddSetpoint(string caption, string minText, string maxText)
        {
            SetpointCaption = Ui.Label(caption, Theme.Px(15, FontStyle.Bold), Theme.Text);
            AppliedNote = Ui.Label("", Theme.Px(12), Theme.MutedText);
            Stepper = new NumberStepper { AccessibleDescription = caption };
            Apply = new FlatButton("Apply", ButtonKind.Primary) { AccessibleName = $"Apply {caption.ToLowerInvariant()}" };
            Slider = new RangeSlider { AccessibleName = caption };
            MinLabel = Ui.Label(minText, Theme.Px(14), Theme.MutedText);
            MaxLabel = Ui.Label(maxText, Theme.Px(14), Theme.MutedText);
            Controls.AddRange(new Control[] { SetpointCaption, AppliedNote, Stepper, Apply, Slider, MinLabel, MaxLabel });
        }

        private int S(float px) => Theme.Scale(this, px);

        private Size IconSize() => new Size(S(Icon.NaturalSize.Width), S(Icon.NaturalSize.Height));

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Icon == null)
                return;

            int right = Width;

            Title.Location = new Point(S(20), S(18));
            Power.Bounds = new Rectangle(right - S(82), S(18), S(60), S(30));
            PowerLabel.Location = new Point(Power.Left - S(16) - PowerLabel.Width, S(24));

            ReadingCaption.Location = new Point(S(20), S(74));
            Reading.Location = new Point(S(18), S(100));

            if (Stepper != null)
            {
                // Right column: 306 px from the right edge (x 250 in a 556 px card)
                int col = right - S(306);
                SetpointCaption!.Location = new Point(col, S(74));
                AppliedNote!.Location = new Point(SetpointCaption.Right + S(8), S(77));
                Stepper.Bounds = new Rectangle(col, S(100), S(180), S(38));
                Apply!.Bounds = new Rectangle(right - S(114), S(101), S(92), S(36));
                Slider!.Bounds = new Rectangle(col - S(8), S(150), S(300), S(20));
                MinLabel!.Location = new Point(col, S(177));
                MaxLabel!.Location = new Point(right - S(22) - MaxLabel.Width, S(177));

                // Figma artwork at its own size, centred between the reading and the setpoint
                // (about y 135 in the card) and never overlapping either
                Size icon = IconSize();
                int iconX = Math.Max(Reading.Right + S(16), (Reading.Right + col - icon.Width) / 2);
                Icon.Bounds = new Rectangle(Math.Min(iconX, col - icon.Width - S(12)), S(124) - icon.Height / 2, icon.Width, icon.Height);
            }
            else
            {
                // Figma: centred about 104 px from the right edge and 121 px down
                Size icon = IconSize();
                Icon.Bounds = new Rectangle(right - S(104) - icon.Width / 2, S(121) - icon.Height / 2, icon.Width, icon.Height);
            }
        }
    }

    // Figma "03 Equipment controls": room selector, HVAC / ventilation / humidifier /
    // dehumidifier cards, the automatic room alarm and the P32 medical equipment.
    internal sealed class ControlsPage : PageBase
    {
        private readonly SelectBox roomSelect = new SelectBox(inline: true);
        private readonly Label connection;
        private readonly Label notice;
        private readonly EquipmentCard hvac;
        private readonly EquipmentCard ventilation;
        private readonly EquipmentCard humidifier;
        private readonly EquipmentCard dehumidifier;
        private readonly Label alarmStatus;
        private readonly Label alarmDot;
        private readonly FlatButton reviewAlarm;
        private readonly TableLayoutPanel medicalRow;
        private readonly List<(MedicalEquipment Device, ToggleSwitch Switch, Label State, Label Status)> medical = new();
        private Room? medicalRoom;

        public ControlsPage(AppState state) : base(state)
        {
            SetMinimumContent(1060, 980);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                BackColor = Theme.Canvas,
                Margin = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            layout.Controls.Add(Ui.PageHeading("Equipment controls", "Manage environmental equipment for the selected clinical room."));

            // Selected room bar
            CardPanel roomBar = new CardPanel { Dock = DockStyle.Fill, Height = S(60), Padding = new Padding(S(20), 0, S(20), 0), Margin = new Padding(0, 0, 0, S(20)) };
            Label roomCaption = Ui.Label("Selected room", Theme.Px(13), Theme.MutedText);
            roomSelect.SetItems(State.Rooms.Select(AppState.RoomLabel));
            roomSelect.AccessibleName = "Selected room";
            roomSelect.FitToItems();
            roomSelect.Height = S(36);
            roomSelect.SelectedIndexChanged += (_, _) => State.RoomIndex = roomSelect.SelectedIndex;
            connection = Ui.Label("●  Connected", Theme.Px(13, FontStyle.Bold), Theme.Action);

            // Messages (role restrictions and command results) sit in the room bar, so the cards never move
            notice = Ui.Label("", Theme.Px(13, FontStyle.Bold), Theme.MutedText);
            notice.Visible = false;
            notice.TextChanged += (_, _) => roomBar.PerformLayout();
            roomBar.Controls.AddRange(new Control[] { roomCaption, roomSelect, notice, connection });
            roomBar.Layout += (_, _) =>
            {
                roomCaption.Location = new Point(S(20), (roomBar.Height - roomCaption.Height) / 2);
                roomSelect.Location = new Point(S(130), (roomBar.Height - roomSelect.Height) / 2);
                connection.Location = new Point(roomBar.Width - S(20) - connection.Width, (roomBar.Height - connection.Height) / 2);
                notice.Location = new Point(Math.Max(roomSelect.Right + S(24), connection.Left - S(32) - notice.Width), (roomBar.Height - notice.Height) / 2);
            };
            layout.Controls.Add(roomBar);

            // Equipment cards, two per row
            hvac = new EquipmentCard("HVAC", "Room temperature", EquipmentKind.AirConditioner);
            hvac.AddSetpoint("Temperature setpoint", "16 °C", "30 °C");
            SetUpSetpoint(hvac, 16, 30, 0.5, v => $"{v:0.0} °C", ApplyTemperature);
            hvac.Power.ToggleRequested += (_, _) =>
            {
                Room room = State.Room;
                bool turnOn = !room.HVAC.IsOn;
                if (Busy(room, room.HVAC.DeviceID) || (!turnOn && !ConfirmTurnOff("HVAC", "Room temperature will no longer be controlled.")))
                    return;
                Send(State.Commands.SwitchAsync(room, room.HVAC.DeviceID, "HVAC", turnOn, turnOn ? "HVACOn" : "HVACOff",
                    c => c.SetHVAC(room, turnOn)));
            };

            ventilation = new EquipmentCard("Ventilation", "Fan status", EquipmentKind.Fan);
            ventilation.AddSetpoint("Fan speed", "0 %", "100 %");
            SetUpSetpoint(ventilation, 0, 100, 5, v => $"{v:0} %", ApplyFanSpeed);
            ventilation.Power.ToggleRequested += (_, _) =>
            {
                Room room = State.Room;
                bool turnOn = !room.Ventilation.IsOn;
                if (Busy(room, room.Ventilation.DeviceID) || (!turnOn && !ConfirmTurnOff("ventilation", "Fresh air will stop moving through the room.")))
                    return;
                Send(State.Commands.SwitchAsync(room, room.Ventilation.DeviceID, "Ventilation", turnOn, turnOn ? "VentilationOn" : "VentilationOff",
                    c => c.SetVentilation(room, turnOn)));
            };

            humidifier = new EquipmentCard("Humidifier", "Room humidity", EquipmentKind.Humidifier);
            humidifier.Power.ToggleRequested += (_, _) =>
            {
                Room room = State.Room;
                bool turnOn = !room.Humidifier.IsOn;
                if (Busy(room, room.Humidifier.DeviceID))
                    return;
                Send(State.Commands.SwitchAsync(room, room.Humidifier.DeviceID, "Humidifier", turnOn, turnOn ? "HumidifierOn" : "HumidifierOff",
                    c => c.SetHumidifier(room, turnOn)));
            };

            dehumidifier = new EquipmentCard("Dehumidifier", "Room humidity", EquipmentKind.Dehumidifier);
            dehumidifier.Power.ToggleRequested += (_, _) =>
            {
                Room room = State.Room;
                bool turnOn = !room.Dehumidifier.IsOn;
                if (Busy(room, room.Dehumidifier.DeviceID))
                    return;
                Send(State.Commands.SwitchAsync(room, room.Dehumidifier.DeviceID, "Dehumidifier", turnOn, turnOn ? "DehumidifierOn" : "DehumidifierOff",
                    c => c.SetDehumidifier(room, turnOn)));
            };

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Height = S(228) * 2 + S(20),
                BackColor = Theme.Canvas,
                Margin = new Padding(0, 0, 0, S(20))
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(228)));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(228)));
            hvac.Margin = new Padding(0, 0, S(10), S(20));
            ventilation.Margin = new Padding(S(10), 0, 0, S(20));
            humidifier.Margin = new Padding(0, 0, S(10), 0);
            dehumidifier.Margin = new Padding(S(10), 0, 0, 0);
            grid.Controls.Add(hvac, 0, 0);
            grid.Controls.Add(ventilation, 1, 0);
            grid.Controls.Add(humidifier, 0, 1);
            grid.Controls.Add(dehumidifier, 1, 1);
            layout.Controls.Add(grid);

            // Room alarm: automatic, managed by AlarmManager; there is no switch to silence it
            CardPanel alarmCard = new CardPanel { Dock = DockStyle.Fill, Height = S(88), Padding = new Padding(0), Margin = new Padding(0) };
            Label alarmTitle = Ui.Label("Room alarm  •  Automatic control", Theme.Px(15, FontStyle.Bold), Theme.Text);
            alarmDot = Ui.Label("●", Theme.Px(12), Theme.Action);
            alarmStatus = Ui.Label("No active critical alert", Theme.Px(13, FontStyle.Bold), Theme.Action);
            reviewAlarm = new FlatButton("Review alert", ButtonKind.Primary) { Size = new Size(S(124), S(36)) };
            reviewAlarm.Click += (_, _) => State.Navigate("alarms");
            alarmCard.Controls.AddRange(new Control[] { alarmTitle, alarmDot, alarmStatus, reviewAlarm });
            alarmCard.Layout += (_, _) =>
            {
                alarmTitle.Location = new Point(S(20), S(16));
                alarmDot.Location = new Point(S(20), S(42));
                alarmStatus.Location = new Point(S(36), S(42));
                reviewAlarm.Location = new Point(alarmCard.Width - S(20) - reviewAlarm.Width, (alarmCard.Height - reviewAlarm.Height) / 2);
            };
            layout.Controls.Add(alarmCard);

            // P32 medical equipment, kept as a compact row under the Figma cards
            Label medicalTitle = Ui.Label("Medical equipment", Theme.Px(16, FontStyle.Bold), Theme.Text);
            medicalTitle.Margin = new Padding(0, S(24), 0, S(10));
            layout.Controls.Add(medicalTitle);
            medicalRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                Height = S(76),
                BackColor = Theme.Canvas,
                Margin = new Padding(0)
            };
            for (int i = 0; i < 3; i++)
                medicalRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            layout.Controls.Add(medicalRow);

            for (int i = 0; i < layout.Controls.Count; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Controls.Add(layout);

            State.RoomChanged += (_, _) => { if (Visible) ShowRoom(); };
            State.Commands.Changed += OnCommandChanged;
        }

        private void SetUpSetpoint(EquipmentCard card, double min, double max, double step,
                                   Func<double, string> format, Action<double> apply)
        {
            NumberStepper stepper = card.Stepper!;
            RangeSlider slider = card.Slider!;
            stepper.Minimum = slider.Minimum = min;
            stepper.Maximum = slider.Maximum = max;
            stepper.Step = slider.Step = step;
            stepper.Format = format;

            // Stepper and slider show the same pending value; nothing is sent until Apply
            stepper.ValueChanged += (_, _) => { slider.SetSilently(stepper.Value); ShowPending(card, format); };
            slider.ValueChanged += (_, _) => { stepper.SetSilently(slider.Value); ShowPending(card, format); };
            card.Apply!.Click += (_, _) => apply(stepper.Value);
        }

        private double AppliedValue(EquipmentCard card)
        {
            return card == hvac ? State.Room.HVAC.TemperatureSetpoint : State.Room.Ventilation.FanSpeed;
        }

        // Shows the applied value next to the caption while a different value is pending
        private void ShowPending(EquipmentCard card, Func<double, string> format)
        {
            double applied = AppliedValue(card);
            bool pending = Math.Abs(card.Stepper!.Value - applied) > 1e-9;
            card.AppliedNote!.Text = pending ? $"(applied {format(applied)})" : "";
            card.Apply!.Enabled = pending && State.Can(Permission.ControlEquipment) && !State.Commands.IsBusy(State.Room.RoomID, DeviceOf(card));
        }

        private void ApplyTemperature(double value)
        {
            Room room = State.Room;
            if (Busy(room, room.HVAC.DeviceID))
                return;
            Send(State.Commands.ChangeAsync(room, room.HVAC.DeviceID, "HVAC", "TemperatureSetpoint",
                $"Temperature setpoint changed to {value:0.0} °C.", $"Temperature setpoint set to {value:0.0} °C in {room.RoomID}.",
                c => c.SetTemperature(room, value)));
        }

        private void ApplyFanSpeed(double value)
        {
            Room room = State.Room;
            int speed = (int)Math.Round(value);
            if (Busy(room, room.Ventilation.DeviceID))
                return;
            Send(State.Commands.ChangeAsync(room, room.Ventilation.DeviceID, "Ventilation", "FanSpeedChange",
                $"Fan speed changed to {speed}%.", $"Fan speed set to {speed} % in {room.RoomID}.",
                c => c.SetFanSpeed(room, speed)));
        }

        // A unit already answering a command ignores further clicks until it has responded
        private bool Busy(Room room, string deviceId)
        {
            if (!State.Commands.IsBusy(room.RoomID, deviceId))
                return false;
            ShowNotice("Please wait, the equipment is still responding.", Theme.MutedText);
            return true;
        }

        // Commands run in the background with realistic response times; the screen and the
        // 2-second monitoring keep running. Progress and results arrive through OnCommandChanged.
        private async void Send(Task<bool> command)
        {
            ShowStates();
            try
            {
                await command;
            }
            catch (Exception ex)
            {
                // Never let a command problem close the app; the equipment keeps its last state
                if (!IsDisposed)
                    ShowNotice($"Command could not be completed: {ex.Message}", Theme.Critical);
            }
        }

        private void OnCommandChanged(object? sender, EquipmentCommandEventArgs e)
        {
            if (IsDisposed)
                return;
            if (InvokeRequired)
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() => OnCommandChanged(sender, e)));
                return;
            }

            bool thisRoom = e.RoomID == State.Room.RoomID;
            if (Visible)
            {
                ShowStates();
                // A confirmed setpoint becomes the applied value on its card
                if (thisRoom && e.Step == EquipmentCommandStep.Succeeded)
                {
                    if (e.DeviceID == State.Room.HVAC.DeviceID)
                        ResetSetpoint(hvac);
                    else if (e.DeviceID == State.Room.Ventilation.DeviceID)
                        ResetSetpoint(ventilation);
                }
            }

            // Progress is shown for the room on screen; results are always shown (they name their room)
            if (!thisRoom && !e.Finished)
                return;
            Color colour = e.Step switch
            {
                EquipmentCommandStep.Succeeded => Theme.Action,
                EquipmentCommandStep.Failed or EquipmentCommandStep.Rejected => Theme.Critical,
                EquipmentCommandStep.Progress => Theme.Warning,
                _ => Theme.MutedText
            };
            string message = !thisRoom && e.Step == EquipmentCommandStep.Failed ? $"{e.RoomID}: {e.Message}" : e.Message;
            ShowNotice(message, colour);
        }

        private void ShowNotice(string text, Color colour)
        {
            notice.Text = text;
            notice.ForeColor = colour;
            notice.Visible = true;
        }

        public override void OnShown()
        {
            ShowRoom();
        }

        public override void OnSessionChanged()
        {
            ShowRoom();
        }

        public override void OnDataUpdated()
        {
            ShowReadings();
        }

        // Shows the selected room's equipment, resetting any pending setpoint to the applied one
        private void ShowRoom()
        {
            Room room = State.Room;
            roomSelect.SelectedIndex = State.RoomIndex;
            bool canControl = State.Can(Permission.ControlEquipment);

            foreach (EquipmentCard card in new[] { hvac, ventilation })
                ResetSetpoint(card);

            if (!canControl && State.Session != null)
                ShowNotice($"View only · {State.Session.RoleName}s cannot change equipment", Theme.MutedText);
            else
                notice.Visible = false;

            BuildMedicalRow(room, canControl);
            ShowReadings();
        }

        private string DeviceOf(EquipmentCard card) => card == hvac ? State.Room.HVAC.DeviceID : State.Room.Ventilation.DeviceID;

        // Puts the applied setpoint back on the card (after a room change or a confirmed command)
        private void ResetSetpoint(EquipmentCard card)
        {
            double applied = AppliedValue(card);
            card.Stepper!.SetSilently(applied);
            card.Slider!.SetSilently(applied);
            ShowPending(card, card.Stepper.Format);
        }

        // Each unit's state: OFF, PENDING, STARTING, RUNNING, STOPPING or FAILED. While a unit is
        // responding, its switch shows where it is going and its controls wait for the answer.
        private void ShowStates()
        {
            Room room = State.Room;
            bool canControl = State.Can(Permission.ControlEquipment);
            ShowPower(hvac, room, room.HVAC.DeviceID, room.HVAC.IsOn, canControl);
            ShowPower(ventilation, room, room.Ventilation.DeviceID, room.Ventilation.IsOn, canControl);
            ShowPower(humidifier, room, room.Humidifier.DeviceID, room.Humidifier.IsOn, canControl);
            ShowPower(dehumidifier, room, room.Dehumidifier.DeviceID, room.Dehumidifier.IsOn, canControl);

            foreach (var item in medical)
            {
                EquipmentState state = State.Commands.StateOf(room.RoomID, item.Device.DeviceID, item.Device.IsOn);
                bool busy = State.Commands.IsBusy(room.RoomID, item.Device.DeviceID);
                item.Switch.Checked = State.Commands.TargetOf(room.RoomID, item.Device.DeviceID) ?? item.Device.IsOn;
                item.Switch.Enabled = canControl && !busy;
                (item.State.Text, item.State.ForeColor) = Describe(state);
                item.Status.Text = $"{item.Device.DeviceID}  ·  {item.Device.Status}";
                item.State.Parent?.PerformLayout();
            }
        }

        private void ShowPower(EquipmentCard card, Room room, string deviceId, bool isOn, bool canControl)
        {
            EquipmentState state = State.Commands.StateOf(room.RoomID, deviceId, isOn);
            bool busy = State.Commands.IsBusy(room.RoomID, deviceId);
            card.Power.Checked = State.Commands.TargetOf(room.RoomID, deviceId) ?? isOn;
            card.Power.Enabled = canControl && !busy;
            (card.PowerLabel.Text, card.PowerLabel.ForeColor) = Describe(state);
            if (card.Stepper != null)
            {
                card.Stepper.Enabled = card.Slider!.Enabled = canControl && !busy;
                ShowPending(card, card.Stepper.Format);
            }
            card.PerformLayout();
        }

        private static (string Text, Color Colour) Describe(EquipmentState state) => state switch
        {
            EquipmentState.Running => ("RUNNING", Theme.Action),
            EquipmentState.Pending => ("PENDING", Theme.Warning),
            EquipmentState.Starting => ("STARTING", Theme.Warning),
            EquipmentState.Stopping => ("STOPPING", Theme.Warning),
            EquipmentState.Failed => ("FAILED", Theme.Critical),
            _ => ("OFF", Theme.MutedText)
        };

        // Live values only; never touches pending setpoints
        private void ShowReadings()
        {
            Room room = State.Room;
            hvac.Reading.Text = Format(room.Sensors.OfType<TemperatureSensor>().FirstOrDefault());
            string humidity = Format(room.Sensors.OfType<HumiditySensor>().FirstOrDefault());
            humidifier.Reading.Text = humidity;
            dehumidifier.Reading.Text = humidity;
            EquipmentState fan = State.Commands.StateOf(room.RoomID, room.Ventilation.DeviceID, room.Ventilation.IsOn);
            ventilation.Reading.Text = fan == EquipmentState.Starting ? "Starting"
                : fan == EquipmentState.Stopping ? "Stopping"
                : !room.Ventilation.IsOn ? "Stopped" : room.Ventilation.FanSpeed > 0 ? "Running" : "Idle";

            bool dbOk = State.Database.PendingWriteCount == 0 && State.Database.LastError == null;
            connection.Text = dbOk ? "●  Connected" : "●  Database unavailable";
            connection.ForeColor = dbOk ? Theme.Action : Theme.Critical;

            bool alarmOn = State.Monitor.Alarms.GetAlarmController(room.RoomID).IsOn;
            alarmDot.ForeColor = alarmStatus.ForeColor = alarmOn ? Theme.Critical : Theme.Action;
            alarmStatus.Text = alarmOn ? "Active critical alert" : "No active critical alert";
            reviewAlarm.Text = alarmOn ? "Review alert" : "Alarm history";
            reviewAlarm.Kind = alarmOn ? ButtonKind.Primary : ButtonKind.Secondary;

            ShowStates();
        }

        // Unavailable readings say so instead of showing a made-up value
        private static string Format(Sensor? sensor)
        {
            if (sensor == null || sensor.Status == "Failed" || !double.IsFinite(sensor.CurrentValue))
                return "--";
            // One decimal, to match the 22.0 °C setpoint beside it
            return $"{sensor.CurrentValue:0.0} {SensorTile.DisplayUnit(sensor.Unit)}";
        }

        // Asks before a critical device is turned off (UR-04); Cancel keeps it running
        private bool ConfirmTurnOff(string device, string effect)
        {
            string name = char.ToUpper(device[0]) + device[1..];
            return ConfirmDialog.Ask(FindForm(), $"Turn off {device}?",
                $"{name} in {State.Room.RoomID} will be switched off.\n{effect}",
                "The command is recorded in the audit logs.", "Turn off");
        }

        private void BuildMedicalRow(Room room, bool canControl)
        {
            // Only rebuilt when the room changes, so a switch is never removed while it is being clicked
            if (room == medicalRoom)
            {
                foreach (var item in medical)
                    item.Switch.Enabled = canControl;
                return;
            }

            medicalRoom = room;
            medicalRow.SuspendLayout();
            foreach (Control old in medicalRow.Controls.Cast<Control>().ToList())
                old.Dispose();
            medicalRow.Controls.Clear();
            medical.Clear();

            int column = 0;
            foreach (MedicalEquipment device in room.MedicalDevices)
            {
                CardPanel card = new CardPanel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(0),
                    Margin = new Padding(column == 0 ? 0 : S(10), 0, column == 2 ? 0 : S(10), 0)
                };
                Label name = Ui.Label(device.EquipmentName, Theme.Px(15, FontStyle.Bold), Theme.Text);
                Label status = Ui.Label("", Theme.Px(12), Theme.MutedText);
                Label state = Ui.Label("OFF", Theme.Px(13, FontStyle.Bold), Theme.MutedText);
                ToggleSwitch toggle = new ToggleSwitch { AccessibleName = $"{device.EquipmentName} power", Enabled = canControl };
                MedicalEquipment target = device;
                toggle.ToggleRequested += (_, _) =>
                {
                    Room owner = room;
                    bool turnOn = !target.IsOn;
                    if (Busy(owner, target.DeviceID) || (!turnOn && !ConfirmTurnOff(target.EquipmentName, "This medical equipment will stop running.")))
                        return;
                    Send(State.Commands.SwitchAsync(owner, target.DeviceID, target.EquipmentName, turnOn,
                        turnOn ? "MedicalEquipmentOn" : "MedicalEquipmentOff",
                        c => c.SetMedicalEquipment(owner, target, turnOn)));
                };
                card.Controls.AddRange(new Control[] { name, status, state, toggle });
                card.Layout += (_, _) =>
                {
                    name.Location = new Point(S(20), S(16));
                    status.Location = new Point(S(20), S(42));
                    toggle.Bounds = new Rectangle(card.Width - S(80), (card.Height - S(30)) / 2, S(60), S(30));
                    state.Location = new Point(toggle.Left - S(12) - state.Width, (card.Height - state.Height) / 2);
                };
                medicalRow.Controls.Add(card, column++, 0);
                medical.Add((device, toggle, state, status));
            }

            medicalRow.ResumeLayout(true);
        }
    }
}
