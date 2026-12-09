#nullable enable
namespace ClientAPP;

partial class LobbyForm
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        SuspendLayout();

        //
        // LobbyForm
        //
        ClientSize = new Size(1280, 720);
        MinimumSize = new Size(1024, 600);
        BackColor = Color.FromArgb(11, 16, 27);
        Text = "Cờ Tư Lệnh Online - Trang Chủ";

        ResumeLayout(false);
    }
}
