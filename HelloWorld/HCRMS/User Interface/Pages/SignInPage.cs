using System.ComponentModel;
using System.Drawing.Drawing2D;
using HCRMS.Core;

namespace HCRMS
{
    // One role choice on the sign-in screen (Nurse / Healthcare Assistant / Administrator)
    internal sealed class RoleTile : Control
    {
        private bool selected;

        public StaffRole Role { get; }
        public string Description { get; }

        public RoleTile(StaffRole role, string description)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Role = role;
            Description = description;
            Text = UserSession.NameOf(role);
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.RadioButton;
            AccessibleName = $"{Text}, {description}";
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                AccessibleDescription = value ? "Selected" : "";
                Invalidate();
            }
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int s(float v) => Theme.Scale(this, v);

            using (GraphicsPath path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), s(8)))
            using (Brush fill = new SolidBrush(selected ? Theme.ActionTint : Color.FromArgb(0xF6, 0xF8, 0xFA)))
            using (Pen border = new Pen(selected ? Theme.Action : Theme.Border, selected ? 1.5f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            // Radio circle
            float r = s(16);
            RectangleF circle = new RectangleF(s(18), s(18), r, r);
            using (Pen ring = new Pen(Theme.Action, 1.5f))
                g.DrawEllipse(ring, circle);
            if (selected)
            {
                using Brush dot = new SolidBrush(Theme.Action);
                g.FillEllipse(dot, RectangleF.Inflate(circle, -s(3.5f), -s(3.5f)));
            }

            using (Font bold = Theme.Px(17, FontStyle.Bold))
                TextRenderer.DrawText(g, Text, bold, new Point(s(18), s(48)), Theme.Text);
            using (Font small = Theme.Px(13))
                TextRenderer.DrawText(g, Description, small, new Point(s(18), s(78)), Theme.MutedText);

            if (Focused && ShowFocusCues)
            {
                using GraphicsPath ring = Theme.RoundedRect(new RectangleF(2, 2, Width - 5, Height - 5), s(7));
                using Pen pen = new Pen(Theme.Navy, 1.5f) { DashStyle = DashStyle.Dot };
                g.DrawPath(pen, ring);
            }
        }
    }

    // Figma "02 Secure access": role choice, masked six-digit access code, sign in.
    // Demo only: codes are checked against hashes in access-codes.json; no patient data.
    internal sealed class SignInPage : UserControl
    {
        private const int MaxAttempts = 5;

        private readonly AccessCodes? codes;
        private readonly List<RoleTile> tiles = new List<RoleTile>();
        private readonly Panel banner;
        private readonly CardPanel card;
        private readonly Label subtitle;
        private readonly TextBox codeBox;
        private readonly SearchBox codeField;
        private readonly Label error;
        private readonly FlatButton signIn;
        private readonly System.Windows.Forms.Timer lockoutTimer = new System.Windows.Forms.Timer { Interval = 30000 };
        private int failedAttempts;

        public event EventHandler<StaffRole>? SignedIn;
        public event EventHandler<StaffRole>? SignInFailed;

        public SignInPage()
        {
            BackColor = Theme.Canvas;
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            AutoScroll = true;

            codes = AccessCodes.Load(Path.Combine(AppContext.BaseDirectory, AccessCodes.FileName));

            // Navy banner with the product name and welcome line
            banner = new Panel { BackColor = Theme.Navy, Dock = DockStyle.Top, Height = S(230) };
            banner.Paint += PaintBannerBackground;
            banner.Resize += (_, _) => banner.Invalidate();
            Label logo = Ui.Label("HCRMS", Theme.Px(26, FontStyle.Bold), Color.White);
            logo.Location = new Point(S(48), S(36));
            Label product = Ui.Label("Clinical Room Monitoring System", Theme.Px(13), Theme.SidebarMuted);
            product.Location = new Point(S(49), S(74));
            Label welcome = Ui.Label("Welcome to your clinical workspace.", Theme.Px(26, FontStyle.Bold), Color.White);
            welcome.Location = new Point(S(48), S(118));
            banner.Controls.AddRange(new Control[] { logo, product, welcome });

            // Card
            card = new CardPanel { Size = new Size(S(880), S(480)), Padding = new Padding(0) };

            Label title = Ui.Label("Secure staff access", Theme.Px(27, FontStyle.Bold), Theme.Text);
            subtitle = Ui.Label("Choose your role to continue.", Theme.Px(15), Theme.MutedText);

            (StaffRole Role, string Text)[] roles =
            {
                (StaffRole.Nurse, "Clinical monitoring"),
                (StaffRole.HealthcareAssistant, "Room monitoring"),
                (StaffRole.Administrator, "System management")
            };
            for (int i = 0; i < roles.Length; i++)
            {
                RoleTile tile = new RoleTile(roles[i].Role, roles[i].Text);
                tile.Click += (_, _) => SelectRole(tile);
                tile.KeyDown += Tile_KeyDown;
                tiles.Add(tile);
                card.Controls.Add(tile);
            }

            Label codeLabel = Ui.Label("ACCESS CODE", Theme.Px(13, FontStyle.Bold), Theme.MutedText);

            codeField = new SearchBox("Enter 6-digit code")
            {
                Bounds = new Rectangle(S(48), S(290), card.Width - S(96), S(54))
            };
            codeBox = codeField.Input;
            codeBox.UseSystemPasswordChar = true;
            codeBox.MaxLength = 6;
            codeBox.Font = Theme.Px(17);
            codeBox.AccessibleName = "Access code, six digits";
            codeBox.KeyPress += (_, e) => e.Handled = !char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar);
            codeBox.TextChanged += (_, _) => { error.Visible = false; UpdateButton(); };
            codeBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    TrySignIn();
                }
            };

            error = Ui.Label("", Theme.Px(13, FontStyle.Bold), Theme.Critical);
            error.Visible = false;

            signIn = new FlatButton("Sign in securely", ButtonKind.Primary)
            {
                Font = Theme.Px(16, FontStyle.Bold)
            };
            signIn.Click += (_, _) => TrySignIn();

            card.Controls.AddRange(new Control[] { title, subtitle, codeLabel, codeField, error, signIn });

            // Card contents follow the card width (48 px side padding, three equal role tiles)
            card.Layout += (_, _) =>
            {
                int inner = card.Width - S(96);
                title.Location = new Point(S(48), S(40));
                subtitle.Location = new Point(S(49), S(84));
                int tileWidth = (inner - S(2 * 20)) / 3;
                for (int i = 0; i < tiles.Count; i++)
                    tiles[i].Bounds = new Rectangle(S(48) + i * (tileWidth + S(20)), S(128), tileWidth, S(112));
                codeLabel.Location = new Point(S(48), S(266));
                codeField.Bounds = new Rectangle(S(48), S(290), inner, S(54));
                error.Location = new Point(S(48), S(352));
                signIn.Bounds = new Rectangle(S(48), S(382), inner, S(56));
            };


            Controls.Add(card);
            Controls.Add(banner);

            lockoutTimer.Tick += (_, _) =>
            {
                lockoutTimer.Stop();
                failedAttempts = 0;
                error.Visible = false;
                UpdateButton();
            };

            if (codes == null)
                ShowError("Access codes are not set up (access-codes.json is missing). Ask your administrator.");

            SelectRole(tiles[0]);
        }

        private int S(float pixels) => Theme.Scale(this, pixels);

        // Figma "02 Secure access": a faint ICU photo behind the navy banner. The image is built
        // into the app (no download at runtime) and already has the navy overlay applied.
        private static readonly Image? BannerPhoto = LoadBannerPhoto();

        private static Image? LoadBannerPhoto()
        {
            using Stream? stream = typeof(SignInPage).Assembly.GetManifestResourceStream("HCRMS.SigninBackground.jpg");
            if (stream == null)
                return null;
            using Image loaded = Image.FromStream(stream);
            return new Bitmap(loaded);
        }

        // Covers the banner with the photo, keeping its proportions (like Figma's "Fill"),
        // aligned to the top so the monitors stay in view
        private void PaintBannerBackground(object? sender, PaintEventArgs e)
        {
            if (BannerPhoto == null)
                return;
            float scale = Math.Max((float)banner.Width / BannerPhoto.Width, (float)banner.Height / BannerPhoto.Height);
            float width = BannerPhoto.Width * scale;
            float height = BannerPhoto.Height * scale;
            e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(BannerPhoto, (banner.Width - width) / 2, 0, width, height);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (card == null)
                return;

            // Navy photo banner: the top 40% of the screen; the white page fills the rest
            int bannerHeight = Math.Max(S(230), (int)(ClientSize.Height * 0.40));
            if (banner.Height != bannerHeight)
                banner.Height = bannerHeight;

            // Card: most of the central width (62%, between 820 and 1040 px), straddling the
            // banner edge as in the Figma, below the welcome line; the page scrolls on very small windows
            int width = Math.Clamp((int)(ClientSize.Width * 0.62), S(820), S(1040));
            width = Math.Min(width, Math.Max(ClientSize.Width - S(48), S(640)));
            if (card.Width != width)
                card.Width = width;
            int x = Math.Max(S(24), (ClientSize.Width - card.Width) / 2);
            int y = Math.Max(S(176), bannerHeight - card.Height * 2 / 5);
            card.Location = new Point(x + AutoScrollPosition.X, y + AutoScrollPosition.Y);
            AutoScrollMinSize = new Size(card.Width + S(48), card.Bottom - AutoScrollPosition.Y + S(40));
        }

        private void SelectRole(RoleTile tile)
        {
            foreach (RoleTile t in tiles)
                t.Selected = t == tile;
            error.Visible = false;
        }

        private StaffRole SelectedRole => tiles.First(t => t.Selected).Role;

        // Arrow keys move between role tiles, like a radio group
        private void Tile_KeyDown(object? sender, KeyEventArgs e)
        {
            int index = tiles.FindIndex(t => t == sender);
            int next = e.KeyCode switch
            {
                Keys.Left or Keys.Up => Math.Max(index - 1, 0),
                Keys.Right or Keys.Down => Math.Min(index + 1, tiles.Count - 1),
                _ => -1
            };
            if (next >= 0)
            {
                SelectRole(tiles[next]);
                tiles[next].Focus();
                e.Handled = true;
            }
            else if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                SelectRole(tiles[index]);
                codeBox.Focus();
                e.Handled = true;
            }
        }

        private void UpdateButton()
        {
            signIn.Enabled = codes != null && !lockoutTimer.Enabled && codeBox.TextLength == 6;
        }

        private void ShowError(string message)
        {
            error.Text = message;
            error.Visible = true;
            UpdateButton();
        }

        private void TrySignIn()
        {
            if (codes == null || lockoutTimer.Enabled)
                return;

            if (codeBox.TextLength != 6)
            {
                ShowError("Enter your six-digit access code.");
                return;
            }

            StaffRole role = SelectedRole;
            if (codes.Verify(role, codeBox.Text))
            {
                failedAttempts = 0;
                codeBox.Clear();
                error.Visible = false;
                SignedIn?.Invoke(this, role);
                return;
            }

            codeBox.Clear();
            failedAttempts++;
            SignInFailed?.Invoke(this, role);

            if (failedAttempts >= MaxAttempts)
            {
                lockoutTimer.Start();
                ShowError("Too many incorrect codes. Try again in 30 seconds.");
            }
            else
            {
                ShowError($"That access code is not valid for {UserSession.NameOf(role)}. Please try again.");
            }
        }

        // Shows the screen again after sign-out, or locked with the same role chosen
        public void Reset(StaffRole? lockedRole)
        {
            codeBox.Clear();
            if (codes != null && !lockoutTimer.Enabled)
                error.Visible = false;

            if (lockedRole != null)
            {
                SelectRole(tiles.First(t => t.Role == lockedRole));
                subtitle.Text = "Session locked. Enter your access code to continue.";
            }
            else
            {
                subtitle.Text = "Choose your role to continue.";
            }

            UpdateButton();
            // Focus the code box once the screen is on view (the first time it has no window yet)
            if (IsHandleCreated)
                BeginInvoke(new Action(() => codeBox.Focus()));
            else
                HandleCreated += FocusCodeOnce;
        }

        private void FocusCodeOnce(object? sender, EventArgs e)
        {
            HandleCreated -= FocusCodeOnce;
            BeginInvoke(new Action(() => codeBox.Focus()));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                lockoutTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
