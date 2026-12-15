using System.Media;
using HCRMS.Core;
using HCRMS.Data;
using HCRMS.Models;

namespace HCRMS
{
    // =====================================================================
    // P17 / Figma redesign - main SCADA window
    // Shows the secure sign-in first, then the sidebar, header and the six pages from the
    // Figma file. Monitoring (2-second polling, SQLite logging, alarms) keeps running whether
    // or not anyone is signed in.
    // =====================================================================
    public partial class SCADADashboard : Form
    {
        private readonly DatabaseManager database;
        private readonly ScadaMonitor monitor;
        private readonly AppState state;

        private readonly Sidebar sidebar = new Sidebar();
        private readonly HeaderBar header = new HeaderBar();
        private readonly StatusBanner banner = new StatusBanner();
        private readonly Panel shell = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        private readonly Panel pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        private readonly SignInPage signIn = new SignInPage();
        private readonly Dictionary<string, PageBase> pages = new Dictionary<string, PageBase>();
        private PageBase? currentPage;

        public SCADADashboard()
        {
            InitializeComponent();
            MinimumSize = new Size(Theme.Scale(this, 1180), Theme.Scale(this, 760));
            WindowState = FormWindowState.Maximized;

            // Create the ICU, NICU and operating room with their seven sensors
            List<Room> rooms = RoomFactory.CreateDefaultRooms();

            // Use CSV files from the SimulatedData folder if there are any,
            // otherwise use the built-in simulator
            string dataFolder = Path.Combine(AppContext.BaseDirectory, "SimulatedData");
            IReadingSource source = ReadingSources.Create(dataFolder, rooms);

            database = new DatabaseManager(DatabaseManager.DefaultDatabasePath());
            monitor = new ScadaMonitor(rooms, source, database);
            state = new AppState(monitor, database, source.Description);

            // Pages (Figma frames 01, 03, 05, 06, 07, 08)
            pages["dashboard"] = new DashboardPage(state);
            pages["controls"] = new ControlsPage(state);
            pages["alarms"] = new AlarmHistoryPage(state);
            pages["history"] = new HistoricalDataPage(state);
            pages["audit"] = new AuditLogsPage(state);
            pages["settings"] = new SettingsPage(state);
            foreach (PageBase page in pages.Values)
            {
                page.Visible = false;
                pageHost.Controls.Add(page);
            }

            // Shell: sidebar on the left, header on top, the page underneath
            shell.Controls.Add(pageHost);
            shell.Controls.Add(banner);
            shell.Controls.Add(header);
            shell.Controls.Add(sidebar);
            shell.Visible = false;
            Controls.Add(shell);
            Controls.Add(signIn);

            sidebar.PageSelected += (_, key) => ShowPage(key);
            sidebar.SignOutClicked += (_, _) => SignOut();
            header.AccountSettingsClicked += (_, _) =>
            {
                ((SettingsPage)pages["settings"]).ShowGeneralTab();
                ShowPage("settings");
            };
            header.LockClicked += (_, _) => LockSession();
            header.SignOutClicked += (_, _) => SignOut();
            state.NavigationRequested += (_, key) => ShowPage(key);
            banner.ReviewClicked += (_, _) => ShowPage("dashboard");

            // Critical alerts sound an alarm so they cannot easily be missed (UR-02)
            monitor.AlertRaised += (_, alert) =>
            {
                if (alert.Level == "Critical")
                    SystemSounds.Hand.Play();
            };
            state.SignOutRequested += (_, _) => SignOut();
            signIn.SignedIn += (_, role) => SignIn(role);
            signIn.SignInFailed += (_, role) =>
                database.LogEvent(null, null, "SignInFailed", $"Incorrect access code entered for {UserSession.NameOf(role)}.", "System");

            // Save the rooms and sensors, then read the first values
            monitor.Start();
            monitor.Poll();
            state.RecordReadings();

            ShowSignIn(null);
            tmrPoll.Start();
        }

        // =====================================
        // Sign-in, sign-out and lock
        // =====================================

        private void ShowSignIn(StaffRole? lockedRole)
        {
            shell.Visible = false;
            signIn.Visible = true;
            signIn.BringToFront();
            signIn.Reset(lockedRole);
        }

        private void SignIn(StaffRole role)
        {
            monitor.Session = new UserSession(role);
            database.LogEvent(null, null, "SignIn", $"{UserSession.NameOf(role)} signed in (demo access).", UserSession.NameOf(role));

            sidebar.ShowSession(monitor.Session);
            header.ShowSession(monitor.Session);
            foreach (PageBase page in pages.Values)
                page.OnSessionChanged();

            signIn.Visible = false;
            shell.Visible = true;
            shell.BringToFront();
            ShowPage("dashboard");
        }

        // Asks for confirmation (Figma sign-out dialog), then returns to the sign-in screen
        private void SignOut()
        {
            UserSession? session = monitor.Session;
            if (session == null || !SignOutDialog.Confirm(this))
                return;

            state.Commands.CancelAll("signed out");
            database.LogEvent(null, null, "SignOut", $"{session.RoleName} signed out.", session.RoleName);
            monitor.Session = null;
            ShowSignIn(null);
        }

        // Locks the screen; the same role signs in again with their code
        private void LockSession()
        {
            UserSession? session = monitor.Session;
            if (session == null)
                return;

            state.Commands.CancelAll("session locked");
            database.LogEvent(null, null, "SessionLocked", $"{session.RoleName} locked the session.", session.RoleName);
            monitor.Session = null;
            ShowSignIn(session.Role);
        }

        // =====================================
        // Navigation and polling
        // =====================================

        private void ShowPage(string key)
        {
            if (!pages.TryGetValue(key, out PageBase? page) || monitor.Session == null)
                return;

            if (currentPage != null && currentPage != page)
                currentPage.Visible = false;

            currentPage = page;
            sidebar.Select(key);
            page.Visible = true;
            page.BringToFront();
            page.OnShown();
        }

        // Reads new values every 2 seconds (NFR-01) and refreshes the open page
        private void tmrPoll_Tick(object? sender, EventArgs e)
        {
            try
            {
                monitor.Poll();
                state.RecordReadings();
                if (shell.Visible)
                {
                    banner.ShowStatus(state);
                    currentPage?.OnDataUpdated();
                }
            }
            catch (Exception ex)
            {
                // Keep monitoring even if one refresh fails; the problem is logged
                database.LogEvent(null, null, "RefreshError", ex.Message, "System");
            }
        }

        // Saves anything still waiting and logs the stop
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            tmrPoll.Stop();
            state.Commands.CancelAll("application closed");
            if (monitor.Session != null)
                database.LogEvent(null, null, "SignOut", $"{monitor.Session.RoleName} signed out (application closed).", monitor.Session.RoleName);
            monitor.Stop();
            base.OnFormClosing(e);
        }
    }
}
