namespace LEGOBuilder.Windows.Shell;

/// <summary>메인 창</summary>
public sealed class MainForm : Form
{
    public MainForm()
    {
        AppBranding.Apply(this);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1024, 720);
        BackColor = Theme.Background;
        Font = Theme.Body;

        Controls.Add(new Label
        {
            Text = AppBranding.Title,
            ForeColor = Theme.Text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
        });
    }
}
