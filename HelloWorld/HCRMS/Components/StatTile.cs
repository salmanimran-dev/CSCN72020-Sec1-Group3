using System.ComponentModel;
namespace HCRMS
{
    // Figma summary card: a small caption and a large number ("Active alerts  02")
    internal class StatTile : CardPanel
    {
        private readonly Label value;
        private readonly Label captionLabel;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Caption
        {
            get { return captionLabel.Text; }
            set { captionLabel.Text = value; }
        }

        public StatTile(string caption)
        {
            Padding = new Padding(18, 14, 18, 12);
            Height = 84;
            Margin = new Padding(0, 0, Theme.Gap, 0);
            Dock = DockStyle.Fill;

            captionLabel = Ui.Label(caption, Theme.Px(14, FontStyle.Bold), Theme.MutedText);
            captionLabel.Dock = DockStyle.Top;

            value = Ui.Label("--", Theme.Px(28, FontStyle.Bold), Theme.Text);
            value.Dock = DockStyle.Top;
            value.Padding = new Padding(0, 4, 0, 0);

            Controls.Add(value);
            Controls.Add(captionLabel);
        }

        public void SetValue(int number, Color colour)
        {
            value.Text = number.ToString("00");
            value.ForeColor = colour;
        }

        public void SetText(string text, Color colour)
        {
            value.Text = text;
            value.ForeColor = colour;
        }
    }
}
