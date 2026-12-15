namespace HCRMS
{
    partial class SCADADashboard
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        ///  Figma redesign: the sidebar, header and pages are built in code
        ///  (SCADADashboard.cs and the Pages folder) so they match the Figma file.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            tmrPoll = new System.Windows.Forms.Timer(components);
            SuspendLayout();
            //
            // tmrPoll
            //
            tmrPoll.Interval = 2000;
            tmrPoll.Tick += tmrPoll_Tick;
            //
            // SCADADashboard
            //
            // Sizes are scaled for the screen in code (Theme.Scale), so no automatic scaling here
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(243, 246, 249);
            ClientSize = new Size(1440, 900);
            MinimumSize = new Size(1180, 760);
            Name = "SCADADashboard";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "HCRMS – Hospital Critical Room Monitoring System";
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Timer tmrPoll;
    }
}
