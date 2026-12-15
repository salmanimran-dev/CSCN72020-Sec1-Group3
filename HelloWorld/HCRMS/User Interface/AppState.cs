using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // Figma redesign - what every page shares: the monitor, the database, the selected room
    // and the signed-in staff member. Pages talk to each other through this object.
    internal sealed class AppState
    {
        private int roomIndex;

        public ScadaMonitor Monitor { get; }
        public DatabaseManager Database { get; }
        public string SourceDescription { get; }

        // Equipment commands with realistic response times (Controls page)
        public EquipmentCommands Commands { get; }

        public AppState(ScadaMonitor monitor, DatabaseManager database, string sourceDescription)
        {
            Monitor = monitor;
            Database = database;
            SourceDescription = sourceDescription;
            Commands = new EquipmentCommands(monitor.Controllers, EquipmentTiming.Realistic);
        }

        // Recent readings per sensor for the small trend lines (about 5 minutes at one reading
        // every 2 seconds). Kept in memory, so the lines need no extra database queries.
        public const int RecentCount = 150;
        private readonly Dictionary<(string RoomID, string DeviceID), Queue<double?>> recent = new();

        // Called after each poll; the first call starts from the last 5 minutes saved in SQLite
        public void RecordReadings()
        {
            foreach (Room room in Rooms)
            {
                foreach (Sensor sensor in room.Sensors)
                {
                    var key = (room.RoomID, sensor.DeviceID);
                    if (!recent.TryGetValue(key, out Queue<double?>? queue))
                    {
                        queue = new Queue<double?>(Database.GetReadings(room.RoomID, sensor.DeviceID, DateTime.Now.AddMinutes(-5))
                            .TakeLast(RecentCount - 1).Select(r => r.Value));
                        recent[key] = queue;
                    }
                    queue.Enqueue(sensor.Status == "Failed" || !double.IsFinite(sensor.CurrentValue) ? null : sensor.CurrentValue);
                    while (queue.Count > RecentCount)
                        queue.Dequeue();
                }
            }
        }

        public IReadOnlyList<double?> Recent(string roomId, string deviceId)
        {
            return recent.TryGetValue((roomId, deviceId), out Queue<double?>? queue) ? queue.ToArray() : Array.Empty<double?>();
        }

        public IReadOnlyList<Room> Rooms => Monitor.Rooms;
        public UserSession? Session => Monitor.Session;

        public bool Can(Permission permission) => Session?.Can(permission) ?? false;

        // Room picked on any page; the other pages follow it
        public int RoomIndex
        {
            get { return roomIndex; }
            set
            {
                int index = Math.Clamp(value, 0, Rooms.Count - 1);
                if (index == roomIndex)
                    return;
                roomIndex = index;
                RoomChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public Room Room => Rooms[roomIndex];

        public event EventHandler? RoomChanged;

        // Asks the window to open a page ("dashboard", "controls", "alarms", ...)
        public event EventHandler<string>? NavigationRequested;
        public void Navigate(string page) => NavigationRequested?.Invoke(this, page);

        // Asks the window to sign out (with confirmation) or lock the session
        public event EventHandler? SignOutRequested;
        public void RequestSignOut() => SignOutRequested?.Invoke(this, EventArgs.Empty);

        public static string RoomLabel(Room room) => $"{room.RoomID}  /  {RoomTypeName(room)}";

        public static string RoomTypeName(Room room) => room.RoomType switch
        {
            "ICU" => "Intensive care",
            "NICU" => "Neonatal intensive care",
            "OR" => "Operating room",
            _ => room.RoomType
        };
    }

    // Base for every page: canvas background, Figma page padding and scrolling on small windows
    internal class PageBase : UserControl
    {
        protected AppState State { get; }

        public PageBase(AppState state)
        {
            State = state;
            BackColor = Theme.Canvas;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            DoubleBuffered = true;
            Padding = new Padding(36, 28, 36, 24);
        }

        // Smallest size before the page scrolls instead of squeezing its content
        protected void SetMinimumContent(int width, int height)
        {
            AutoScrollMinSize = new Size(Theme.Scale(this, width), Theme.Scale(this, height));
        }

        protected int S(float pixels) => Theme.Scale(this, pixels);

        // Called when the page is opened
        public virtual void OnShown() { }

        // Called after each 2-second poll while the page is open
        public virtual void OnDataUpdated() { }

        // Called when the signed-in role changes, to enable or disable actions
        public virtual void OnSessionChanged() { }

        // Runs a command and turns a refusal or failure into a clear message
        protected static string? TryRun(Action command)
        {
            try
            {
                command();
                return null;
            }
            catch (PermissionDeniedException ex)
            {
                return ex.Message;
            }
            catch (ArgumentException ex)
            {
                return ex.Message.Split(" (Parameter")[0];
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        }
    }
}
