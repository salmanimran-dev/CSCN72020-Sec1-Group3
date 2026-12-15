using HCRMS.Models;

namespace HCRMS.Core
{
    // What an equipment card shows. Pending: the command is on its way to the unit.
    // Starting / Stopping: the unit has the command and is spinning up or down.
    // Failed: the unit did not accept the last command and kept its previous state.
    public enum EquipmentState { Off, Pending, Starting, Running, Stopping, Failed }

    // How long equipment takes to respond. Send: the command reaching the unit.
    // Confirm: the unit starting, stopping or applying a setpoint and reporting back.
    public sealed record EquipmentTiming(TimeSpan Send, TimeSpan Confirm)
    {
        public static EquipmentTiming Realistic { get; } =
            new EquipmentTiming(TimeSpan.FromMilliseconds(700), TimeSpan.FromMilliseconds(1800));

        public static EquipmentTiming Instant { get; } = new EquipmentTiming(TimeSpan.Zero, TimeSpan.Zero);
    }

    public enum EquipmentCommandStep { Progress, Succeeded, Failed, Rejected, Cancelled, Busy }

    public sealed class EquipmentCommandEventArgs : EventArgs
    {
        public EquipmentCommandEventArgs(string roomId, string deviceId, EquipmentState state,
                                         EquipmentCommandStep step, string message)
        {
            RoomID = roomId;
            DeviceID = deviceId;
            State = state;
            Step = step;
            Message = message;
        }

        public string RoomID { get; }
        public string DeviceID { get; }
        public EquipmentState State { get; }
        public EquipmentCommandStep Step { get; }
        public string Message { get; }
        public bool Finished => Step != EquipmentCommandStep.Progress;
    }

    // Sends equipment commands with realistic response times, without blocking the screen or
    // the 2-second monitoring. One command at a time per device in each room. The change itself
    // goes through ControllerManager only once the unit confirms, so the audit log records
    // Success only for confirmed commands. Alarms never pass through here, so they are not delayed.
    public sealed class EquipmentCommands
    {
        private sealed class InFlight
        {
            public InFlight(Room room, string deviceId, string command, string details, bool? target)
            {
                Room = room;
                DeviceID = deviceId;
                Command = command;
                Details = details;
                Target = target;
            }

            public Room Room { get; }
            public string DeviceID { get; }
            public string Command { get; }
            public string Details { get; }
            public bool? Target { get; }
            public EquipmentState State { get; set; } = EquipmentState.Pending;
            public CancellationTokenSource Cancel { get; } = new CancellationTokenSource();
            public bool CancelLogged { get; set; }
        }

        private readonly ControllerManager controllers;
        private readonly object sync = new object();
        private readonly Dictionary<(string RoomID, string DeviceID), InFlight> active = new();
        private readonly Dictionary<(string RoomID, string DeviceID), string> failures = new();

        public EquipmentCommands(ControllerManager controllers, EquipmentTiming timing)
        {
            this.controllers = controllers;
            Timing = timing;
        }

        public EquipmentTiming Timing { get; set; }

        public event EventHandler<EquipmentCommandEventArgs>? Changed;

        public bool IsBusy(string roomId, string deviceId)
        {
            lock (sync)
                return active.ContainsKey((roomId, deviceId));
        }

        // The position the switch is moving to while a power command is in progress
        public bool? TargetOf(string roomId, string deviceId)
        {
            lock (sync)
                return active.TryGetValue((roomId, deviceId), out InFlight? command) ? command.Target : null;
        }

        public EquipmentState StateOf(string roomId, string deviceId, bool isOn)
        {
            lock (sync)
            {
                if (active.TryGetValue((roomId, deviceId), out InFlight? command))
                    return command.State;
                if (failures.ContainsKey((roomId, deviceId)))
                    return EquipmentState.Failed;
            }
            return isOn ? EquipmentState.Running : EquipmentState.Off;
        }

        public string? FailureOf(string roomId, string deviceId)
        {
            lock (sync)
                return failures.TryGetValue((roomId, deviceId), out string? reason) ? reason : null;
        }

        // Turns a unit on or off: Pending, then Starting or Stopping, then Running or Off
        public Task<bool> SwitchAsync(Room room, string deviceId, string name, bool turnOn,
                                      string command, Action<ControllerManager> apply)
        {
            return SendAsync(room, deviceId, name, command, $"{name} turned {(turnOn ? "on" : "off")}.", turnOn,
                             turnOn ? EquipmentState.Starting : EquipmentState.Stopping,
                             $"{name} turned {(turnOn ? "on" : "off")} in {room.RoomID}.", apply);
        }

        // Changes a setpoint (temperature, fan speed): Pending until the unit confirms the new value
        public Task<bool> ChangeAsync(Room room, string deviceId, string name, string command,
                                      string details, string done, Action<ControllerManager> apply)
        {
            return SendAsync(room, deviceId, name, command, details, null, EquipmentState.Pending, done, apply);
        }

        // Stops waiting for every command still in progress (sign-out, lock, closing).
        // Each one is logged as Failed straight away, with the person who sent it.
        public void CancelAll(string reason)
        {
            List<InFlight> cancelled;
            lock (sync)
            {
                cancelled = active.Values.ToList();
                active.Clear();
            }

            foreach (InFlight command in cancelled)
            {
                command.CancelLogged = true;
                try
                {
                    command.Cancel.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // It finished at the same moment; nothing left to stop
                }
                controllers.LogFailed(command.Room, command.DeviceID, command.Command,
                    $"{command.Details} Cancelled before the equipment confirmed it ({reason}).");
                Raise(command.Room.RoomID, command.DeviceID, StateFromTarget(command), EquipmentCommandStep.Cancelled,
                      $"Command cancelled ({reason}).");
            }
        }

        private async Task<bool> SendAsync(Room room, string deviceId, string name, string commandName, string details,
                                           bool? target, EquipmentState confirming, string done,
                                           Action<ControllerManager> apply)
        {
            (string, string) key = (room.RoomID, deviceId);

            // A role without permission is refused at once; ControllerManager logs the refusal
            if (controllers.Session != null && !controllers.Session.Can(Permission.ControlEquipment))
            {
                try
                {
                    apply(controllers);
                }
                catch (PermissionDeniedException ex)
                {
                    Raise(room.RoomID, deviceId, CurrentState(key, target), EquipmentCommandStep.Rejected, ex.Message);
                }
                return false;
            }

            InFlight command = new InFlight(room, deviceId, commandName, details, target);
            bool alreadyBusy;
            lock (sync)
            {
                alreadyBusy = active.ContainsKey(key);
                if (!alreadyBusy)
                {
                    active[key] = command;
                    failures.Remove(key);
                }
            }
            if (alreadyBusy)
            {
                Raise(room.RoomID, deviceId, StateOf(room.RoomID, deviceId, false), EquipmentCommandStep.Busy,
                      $"{name} is still responding to the last command.");
                return false;
            }

            try
            {
                Raise(room.RoomID, deviceId, EquipmentState.Pending, EquipmentCommandStep.Progress, $"Sending command to {name}…");
                await Task.Delay(Timing.Send, command.Cancel.Token);

                command.State = confirming;
                Raise(room.RoomID, deviceId, confirming, EquipmentCommandStep.Progress,
                      confirming == EquipmentState.Starting ? $"{name} starting…"
                      : confirming == EquipmentState.Stopping ? $"{name} stopping…"
                      : $"Waiting for {name} to confirm…");
                await Task.Delay(Timing.Confirm, command.Cancel.Token);

                // Unit confirmed: apply the change and log Success (validation errors are logged as Failed)
                apply(controllers);
                Finish(key, command);
                Raise(room.RoomID, deviceId, StateFromTarget(command, success: true), EquipmentCommandStep.Succeeded, done);
                return true;
            }
            catch (OperationCanceledException)
            {
                // CancelAll has already logged it and told the screen
                Finish(key, command);
                if (!command.CancelLogged)
                    controllers.LogFailed(room, deviceId, commandName, $"{details} Cancelled before the equipment confirmed it.");
                return false;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is PermissionDeniedException)
            {
                string reason = ex is ArgumentException ? ex.Message.Split(" (Parameter")[0] : ex.Message;
                Finish(key, command);
                lock (sync)
                    failures[key] = reason;
                Raise(room.RoomID, deviceId, EquipmentState.Failed, EquipmentCommandStep.Failed,
                      $"{name} did not accept the command: {reason}");
                return false;
            }
        }

        private void Finish((string, string) key, InFlight command)
        {
            lock (sync)
            {
                if (active.TryGetValue(key, out InFlight? current) && current == command)
                    active.Remove(key);
            }
            command.Cancel.Dispose();
        }

        private EquipmentState CurrentState((string RoomID, string DeviceID) key, bool? target)
        {
            lock (sync)
            {
                if (active.TryGetValue(key, out InFlight? command))
                    return command.State;
            }
            return target == true ? EquipmentState.Off : EquipmentState.Running;
        }

        // State after a power command ends: the target on success, otherwise the state it left
        private static EquipmentState StateFromTarget(InFlight command, bool success = false)
        {
            if (command.Target == null)
                return EquipmentState.Running;
            bool isOn = success ? command.Target.Value : !command.Target.Value;
            return isOn ? EquipmentState.Running : EquipmentState.Off;
        }

        private void Raise(string roomId, string deviceId, EquipmentState state, EquipmentCommandStep step, string message)
        {
            Changed?.Invoke(this, new EquipmentCommandEventArgs(roomId, deviceId, state, step, message));
        }
    }
}
