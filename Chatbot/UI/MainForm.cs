namespace Chatbot.UI;

/// <summary>Ana pencere. Sohbet ekranı sonraki adımlarda eklenecek.</summary>
public sealed class MainForm : Form
{
    public MainForm()
    {
        Text = "Sohbet Asistanı";
        ClientSize = new Size(960, 640);
        StartPosition = FormStartPosition.CenterScreen;
    }
}
